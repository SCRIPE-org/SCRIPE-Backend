using System.Text.Json;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions.Compliance;
using Core.Application.Common;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Executes approved DSRs by fanning out to all registered IUserDataProvider / IUserDataAnonymizer / IUserDataRestrictor.
/// Runs every 5 minutes. Batch size: 50. Idempotent.
/// Per-module execution status tracked via DsrModuleExecution — partial failures are retried on next run.
/// </summary>
public class DsrExecutionJob(
    IDataSubjectRequestRepository dsrRepo,
    IDsrModuleExecutionRepository moduleExecRepo,
    IEnumerable<IUserDataProvider> dataProviders,
    IEnumerable<IUserDataAnonymizer> dataAnonymizers,
    IEnumerable<IUserDataRestrictor> dataRestrictors,
    IComplianceUnitOfWork uow,
    ILogger<DsrExecutionJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "compliance-dsr-execution";
    public string CronExpression => "*/5 * * * *"; // Every 5 minutes

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var dsrs = await dsrRepo.GetApprovedForExecutionAsync(batchSize: 50, ct);

        foreach (var dsr in dsrs)
        {
            try
            {
                // Erasure's nuclear-action gate (ErasureConfirmed + grace period) is checked
                // again inside ExecuteErasureAsync, but checking it here too matters: without
                // this, every Approved-but-unconfirmed Erasure DSR would flip straight to
                // Processing -> PartiallyCompleted on this very first tick (ExecuteErasureAsync
                // returns false because the gate blocks it, not because anything failed) --
                // and PartiallyCompleted is not a status GetApprovedForExecutionAsync or
                // ConfirmErasureCommandHandler (which requires Status == Approved) ever look
                // at again, permanently stranding the DSR. Skip it untouched instead, so it
                // stays Approved and eligible for both confirmation and the next tick.
                if (
                    dsr.RequestType == DsrRequestType.Erasure
                    && (
                        !dsr.ErasureConfirmed
                        || (
                            dsr.ErasureExecuteAfter.HasValue
                            && dsr.ErasureExecuteAfter > DateTime.UtcNow
                        )
                    )
                )
                {
                    continue;
                }

                dsr.Status = DsrStatus.Processing;
                dsrRepo.Update(dsr);
                await uow.SaveChangesAsync(ct);

                var allCompleted = dsr.RequestType switch
                {
                    DsrRequestType.Export => await ExecuteExportAsync(dsr, ct),
                    DsrRequestType.Erasure => await ExecuteErasureAsync(dsr, ct),
                    DsrRequestType.Restriction => await ExecuteRestrictionAsync(dsr, false, ct),
                    DsrRequestType.Rectification => true, // Rectification handled manually — admin edits data
                    _ => true,
                };

                dsr.Status = allCompleted ? DsrStatus.Completed : DsrStatus.PartiallyCompleted;
                if (allCompleted)
                    dsr.CompletedAt = DateTime.UtcNow;

                dsr.StatusHistory.Add(
                    new DsrStatusHistory
                    {
                        Id = Guid.NewGuid(),
                        DataSubjectRequestId = dsr.Id,
                        FromStatus = DsrStatus.Processing,
                        ToStatus = dsr.Status,
                        Notes = allCompleted
                            ? "All modules processed successfully"
                            : "Some modules failed — will retry",
                        OccurredAt = DateTime.UtcNow,
                    }
                );

                dsrRepo.Update(dsr);
                await uow.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "[{JobId}] Unhandled error processing DSR {DsrId}",
                    JobId,
                    dsr.Id
                );
            }
        }
    }

    private async Task<bool> ExecuteExportAsync(DataSubjectRequest dsr, CancellationToken ct)
    {
        var allOk = true;
        var existingExecutions = await moduleExecRepo.GetByDsrAsync(dsr.Id, ct);
        var exportData = new Dictionary<string, object>();

        foreach (var provider in dataProviders)
        {
            bool isNew = existingExecutions.All(e => e.ModuleName != provider.ModuleName);
            var exec =
                existingExecutions.FirstOrDefault(e => e.ModuleName == provider.ModuleName)
                ?? new DsrModuleExecution
                {
                    Id = Guid.NewGuid(),
                    DataSubjectRequestId = dsr.Id,
                    ModuleName = provider.ModuleName,
                };

            try
            {
                var section = await provider.ExportUserDataAsync(
                    dsr.SubjectId,
                    (Core.Application.Abstractions.Compliance.SubjectType)dsr.SubjectType,
                    ct
                );
                exportData[provider.ModuleName] = section.Data;

                exec.IsCompleted = true;
                exec.ProcessedCount = section.Data.Count;
                exec.CompletedAt = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                exec.IsCompleted = false;
                exec.ErrorMessage = ex.Message;
                exec.RetryCount++;
                allOk = false;
                logger.LogWarning(
                    ex,
                    "[{JobId}] Export failed for module {Module} on DSR {DsrId}",
                    JobId,
                    provider.ModuleName,
                    dsr.Id
                );
            }

            if (isNew)
                await moduleExecRepo.AddAsync(exec, ct);
            else
                moduleExecRepo.Update(exec);
        }

        if (allOk)
        {
            // Persist the assembled payload so the download endpoint has something real to
            // serve. ExportFileUrl is kept only as the existing "is it ready" signal other
            // code already checks (DTOs, cleanup job) -- the download endpoint itself reads
            // ExportDataJson directly rather than treating this as a real redirect target.
            dsr.ExportDataJson = JsonSerializer.Serialize(exportData);
            dsr.ExportFileUrl = $"/api/v1/compliance/dsr/{dsr.Id}/download";
            dsr.ExportGeneratedAt = DateTime.UtcNow;
        }

        return allOk;
    }

    private async Task<bool> ExecuteErasureAsync(DataSubjectRequest dsr, CancellationToken ct)
    {
        // Safety gate: erasure must be confirmed and past grace period
        if (!dsr.ErasureConfirmed)
            return false;
        if (dsr.ErasureExecuteAfter.HasValue && dsr.ErasureExecuteAfter > DateTime.UtcNow)
            return false;

        var anonymizedToken =
            $"ANONYMIZED-{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(dsr.SubjectId.ToByteArray())).ToLowerInvariant()[..16]}";
        var allOk = true;
        var existingExecutions = await moduleExecRepo.GetByDsrAsync(dsr.Id, ct);

        foreach (var anonymizer in dataAnonymizers)
        {
            bool isNew = existingExecutions.All(e => e.ModuleName != anonymizer.ModuleName);
            var exec =
                existingExecutions.FirstOrDefault(e => e.ModuleName == anonymizer.ModuleName)
                ?? new DsrModuleExecution
                {
                    Id = Guid.NewGuid(),
                    DataSubjectRequestId = dsr.Id,
                    ModuleName = anonymizer.ModuleName,
                };

            if (exec.IsCompleted)
                continue;

            try
            {
                var result = await anonymizer.AnonymizeUserDataAsync(
                    dsr.SubjectId,
                    (Core.Application.Abstractions.Compliance.SubjectType)dsr.SubjectType,
                    anonymizedToken,
                    ct
                );
                exec.IsCompleted = result.Success;
                exec.ProcessedCount = result.FieldsAnonymized;
                exec.ErrorMessage = result.Error;
                exec.CompletedAt = result.Success ? DateTime.UtcNow : null;
                if (!result.Success)
                {
                    allOk = false;
                    exec.RetryCount++;
                }
            }
            catch (Exception ex)
            {
                exec.IsCompleted = false;
                exec.ErrorMessage = ex.Message;
                exec.RetryCount++;
                allOk = false;
                logger.LogWarning(
                    ex,
                    "[{JobId}] Anonymization failed for module {Module} on DSR {DsrId}",
                    JobId,
                    anonymizer.ModuleName,
                    dsr.Id
                );
            }

            if (isNew)
                await moduleExecRepo.AddAsync(exec, ct);
            else
                moduleExecRepo.Update(exec);
        }

        return allOk;
    }

    private async Task<bool> ExecuteRestrictionAsync(
        DataSubjectRequest dsr,
        bool unrestrict,
        CancellationToken ct
    )
    {
        var allOk = true;
        foreach (var restrictor in dataRestrictors)
        {
            try
            {
                var result = unrestrict
                    ? await restrictor.UnrestrictUserDataAsync(
                        dsr.SubjectId,
                        (Core.Application.Abstractions.Compliance.SubjectType)dsr.SubjectType,
                        ct
                    )
                    : await restrictor.RestrictUserDataAsync(
                        dsr.SubjectId,
                        (Core.Application.Abstractions.Compliance.SubjectType)dsr.SubjectType,
                        ct
                    );

                if (!result.Success)
                    allOk = false;
            }
            catch (Exception ex)
            {
                allOk = false;
                logger.LogWarning(
                    ex,
                    "[{JobId}] Restriction failed for module {Module} on DSR {DsrId}",
                    JobId,
                    restrictor.ModuleName,
                    dsr.Id
                );
            }
        }
        return allOk;
    }
}
