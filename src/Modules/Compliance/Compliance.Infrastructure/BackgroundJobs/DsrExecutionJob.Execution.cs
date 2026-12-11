using System.Text.Json;
using Compliance.Application.Common;
using Compliance.Domain.Entities;
using Core.Application.Abstractions.Compliance;
using Core.Application.Documents;
using Microsoft.Extensions.Logging;
using CoreSubjectType = Core.Application.Abstractions.Compliance.SubjectType;

namespace Compliance.Infrastructure.BackgroundJobs;

public partial class DsrExecutionJob
{
    private async Task<bool> ExecuteExportAsync(DataSubjectRequest dsr, CancellationToken ct)
    {
        var allOk = true;
        var existingExecutions = await moduleExecRepo.GetByDsrAsync(dsr.Id, ct);
        var exportData = new Dictionary<string, object>();

        foreach (var provider in dataProviders)
        {
            bool isNew = existingExecutions.All(e => e.ModuleName != provider.ModuleName);
            var exec = existingExecutions.FirstOrDefault(e => e.ModuleName == provider.ModuleName)
                ?? new DsrModuleExecution
                {
                    Id = Guid.NewGuid(),
                    DataSubjectRequestId = dsr.Id,
                    TenantId = dsr.TenantId,
                    ModuleName = provider.ModuleName,
                };

            try
            {
                var section = await provider.ExportUserDataAsync(
                    dsr.SubjectId,
                    (CoreSubjectType)dsr.SubjectType,
                    dsr.TenantId,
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
            if (idEncryption is null)
            {
                throw new InvalidOperationException(
                    "IIdEncryptionService is required to encrypt DSR export bundles and download URLs."
                );
            }

            if (artifactStorage is null)
            {
                throw new InvalidOperationException(
                    "IArtifactStorageService is required to store encrypted DSR export bundles."
                );
            }

            var serializedPayload = JsonSerializer.Serialize(exportData);
            var encryptedEnvelope = DsrExportArtifactHelper.EncryptEnvelope(
                serializedPayload,
                idEncryption
            );
            var blobBytes = DsrExportArtifactHelper.EncodeEnvelopeBytes(encryptedEnvelope);
            var blobKey = DsrExportArtifactHelper.BuildBlobKey(dsr.TenantId, dsr.Id);

            await using var uploadStream = new MemoryStream(blobBytes, writable: false);
            await artifactStorage.UploadAsync(
                DsrExportArtifactHelper.ContainerName,
                blobKey,
                uploadStream,
                "application/octet-stream",
                ArtifactStorageCategory.Dsr,
                ct
            );

            // Never persist unencrypted DSR export payloads in the relational database.
            dsr.ExportDataJson = null;
            dsr.ExportFileUrl = $"/api/v1/compliance/dsr/{idEncryption.Encrypt(dsr.Id)}/download";
            dsr.ExportGeneratedAt = DateTime.UtcNow;
        }

        return allOk;
    }

    private async Task<bool> ExecuteErasureAsync(DataSubjectRequest dsr, CancellationToken ct)
    {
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
            var exec = existingExecutions.FirstOrDefault(e => e.ModuleName == anonymizer.ModuleName)
                ?? new DsrModuleExecution
                {
                    Id = Guid.NewGuid(),
                    DataSubjectRequestId = dsr.Id,
                    TenantId = dsr.TenantId,
                    ModuleName = anonymizer.ModuleName,
                };

            if (exec.IsCompleted)
                continue;

            try
            {
                var result = await anonymizer.AnonymizeUserDataAsync(
                    dsr.SubjectId,
                    (CoreSubjectType)dsr.SubjectType,
                    anonymizedToken,
                    dsr.TenantId,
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
                        (CoreSubjectType)dsr.SubjectType,
                        dsr.TenantId,
                        ct
                    )
                    : await restrictor.RestrictUserDataAsync(
                        dsr.SubjectId,
                        (CoreSubjectType)dsr.SubjectType,
                        dsr.TenantId,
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
