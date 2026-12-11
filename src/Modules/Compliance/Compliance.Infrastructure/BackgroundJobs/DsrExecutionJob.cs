using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Application.Documents;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.Extensions.Logging;
using CoreSubjectType = Core.Application.Abstractions.Compliance.SubjectType;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Executes approved DSRs by fanning out to all registered
/// <see cref="IUserDataProvider"/> / <see cref="IUserDataAnonymizer"/> / <see cref="IUserDataRestrictor"/>
/// implementations within each DSR's verified tenant boundary.
/// Runs every 5 minutes. Batch size: 50. Idempotent.
/// </summary>
public partial class DsrExecutionJob(
    IDataSubjectRequestRepository dsrRepo,
    IDsrModuleExecutionRepository moduleExecRepo,
    IEnumerable<IUserDataProvider> dataProviders,
    IEnumerable<IUserDataAnonymizer> dataAnonymizers,
    IEnumerable<IUserDataRestrictor> dataRestrictors,
    IDsrSubjectOwnershipVerifier subjectOwnershipVerifier,
    IComplianceUnitOfWork uow,
    ILogger<DsrExecutionJob> logger,
    IIdEncryptionService? idEncryption = null,
    IArtifactStorageService? artifactStorage = null
) : IAutoRegisteredJob
{
    /// <inheritdoc />
    public string JobId => "compliance-dsr-execution";

    /// <inheritdoc />
    public string CronExpression => "*/5 * * * *"; // Every 5 minutes

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.ComplianceDsr,
            "DsrExecutionJob.Execute",
            logger
        );
        var dsrs = await dsrRepo.GetApprovedForExecutionAsync(batchSize: 50, ct);

        foreach (var dsr in dsrs)
        {
            try
            {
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

                // Defense-in-depth: re-verify subject ownership and protected-admin guard
                // before any cross-module export, erasure, or restriction runs.
                var guardFailure = await VerifyExecutionOwnershipAsync(dsr, ct);
                if (guardFailure is not null)
                {
                    logger.LogWarning(
                        "[{JobId}] Blocked DSR {DsrId} execution: {Reason}",
                        JobId,
                        dsr.Id,
                        guardFailure
                    );

                    var prevStatus = dsr.Status;
                    dsr.Status = DsrStatus.Rejected;
                    dsr.Resolution = guardFailure;
                    dsr.StatusHistory.Add(
                        new DsrStatusHistory
                        {
                            Id = Guid.NewGuid(),
                            DataSubjectRequestId = dsr.Id,
                            TenantId = dsr.TenantId,
                            FromStatus = prevStatus,
                            ToStatus = DsrStatus.Rejected,
                            Notes = guardFailure,
                            OccurredAt = DateTime.UtcNow,
                        }
                    );
                    dsrRepo.Update(dsr);
                    await uow.SaveChangesAsync(ct);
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
                        TenantId = dsr.TenantId,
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

    private async Task<string?> VerifyExecutionOwnershipAsync(
        DataSubjectRequest dsr,
        CancellationToken ct
    )
    {
        if (dsr.TenantId == Guid.Empty)
            return "Blocked: DSR has invalid empty tenant context.";

        var ownership = await subjectOwnershipVerifier.VerifySubjectAsync(
            dsr.SubjectId,
            (CoreSubjectType)dsr.SubjectType,
            ct
        );

        if (!ownership.Exists)
            return "Blocked: target data subject does not exist.";

        if (dsr.TenantId is { } dsrTenantId && ownership.HomeTenantId != dsrTenantId)
            return "Blocked: target data subject does not belong to the DSR tenant.";

        if (
            ownership.IsProtectedAdmin
            && dsr.RequestType is DsrRequestType.Erasure or DsrRequestType.Restriction
        )
        {
            return "Blocked: protected administrators cannot be erased or restricted.";
        }

        return null;
    }
}
