using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.BackgroundJobs;

/// <summary>
/// Represents the TenantKeyRewrapJob type.
/// </summary>
public partial class TenantKeyRewrapJob
{
    /// <summary>
    /// Processes a single batch of records for a cluster-wide platform rewrap migration session.
    /// Re-encrypts tenant secrets under the new platform key, followed by cluster-wide entity values.
    /// </summary>
    private async Task ProcessClusterRewrapBatchAsync(
        CustomFieldMigrationSession session,
        CancellationToken ct
    )
    {
        // 1. Ensure all tenant secrets are rewrapped under the target platform key
        var allTenantKeys = await context
            .CustomFieldTenantEncryptionKeys.IgnoreQueryFilters()
            .ToListAsync(ct);

        var tenantSecrets = new Dictionary<Guid, (string rawSecret, string tenantCode)>();

        foreach (var tk in allTenantKeys)
        {
            if (string.IsNullOrEmpty(tk.EncryptedTenantSecret))
                continue;

            // Decrypt with previous/source platform key (or active key fallback)
            var raw = encryptionService.DecryptTenantSecret(
                tk.EncryptedTenantSecret,
                session.FromPlatformKeyId
            );
            if (string.IsNullOrEmpty(raw) || raw == tk.EncryptedTenantSecret)
            {
                // Try with active key if fromPlatformKeyId didn't decrypt
                raw = encryptionService.DecryptTenantSecret(tk.EncryptedTenantSecret);
            }

            if (!string.IsNullOrEmpty(raw) && raw != tk.EncryptedTenantSecret)
            {
                if (tk.TenantId.HasValue)
                {
                    tenantSecrets[tk.TenantId.Value] = (raw, tk.TenantCode);
                }

                // Re-encrypt under the new target platform key
                var rewrappedSecret = encryptionService.EncryptTenantSecret(
                    raw,
                    session.ToPlatformKeyId
                );
                if (rewrappedSecret != tk.EncryptedTenantSecret)
                {
                    tk.EncryptedTenantSecret = rewrappedSecret;
                }
            }
        }

        await context.SaveChangesAsync(ct);

        // 2. Query all encrypted entity field values across the cluster
        var query = context
            .EntityFieldValues.IgnoreQueryFilters()
            .Where(v => v.ValueText != null && v.ValueText != "");

        if (session.TotalRecords == 0)
        {
            session.TotalRecords = await query.CountAsync(ct);
            if (session.TotalRecords == 0)
            {
                session.Status = MigrationSessionStatus.Completed;
                session.CompletedAt = DateTime.UtcNow;
                await context.SaveChangesAsync(ct);
                return;
            }
        }

        var candidateValues = await query
            .OrderBy(v => v.Id)
            .Skip(session.ProcessedRecords + session.FailedRecords)
            .Take(BatchSize)
            .ToListAsync(ct);

        if (candidateValues.Count == 0)
        {
            session.Status = MigrationSessionStatus.Completed;
            session.CompletedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
            return;
        }

        foreach (var valueRow in candidateValues)
        {
            if (ct.IsCancellationRequested)
                return;

            if (!encryptionService.IsEncrypted(valueRow.ValueText))
            {
                session.ProcessedRecords++;
                continue;
            }

            var currentKeyId = encryptionService.ParsePlatformKeyId(valueRow.ValueText!);
            if (currentKeyId == session.ToPlatformKeyId)
            {
                session.ProcessedRecords++;
                continue;
            }

            var rowTenantId = valueRow.TenantId ?? Guid.Empty;
            tenantSecrets.TryGetValue(rowTenantId, out var secretInfo);
            var rawSecret = secretInfo.rawSecret;
            var tenantCode = !string.IsNullOrEmpty(secretInfo.tenantCode)
                ? secretInfo.tenantCode
                : "default";

            var decrypted = encryptionService.Decrypt(
                valueRow.ValueText!,
                rowTenantId,
                tenantCode,
                valueRow.OwnerEntityId,
                valueRow.FieldDefinitionId,
                rawSecret
            );

            if (decrypted == "[ENCRYPTED_VALUE_UNREADABLE]" || decrypted == "[KEY_DECOMMISSIONED]")
            {
                session.FailedRecords++;
                continue;
            }

            var currentTenantVer = encryptionService.ParseTenantKeyVersion(valueRow.ValueText!);
            var tenantVersion = currentTenantVer > 0 ? currentTenantVer : 1;

            var rewrapped = encryptionService.Encrypt(
                decrypted,
                rowTenantId,
                tenantCode,
                valueRow.OwnerEntityId,
                valueRow.FieldDefinitionId,
                tenantVersion,
                rawSecret,
                session.ToPlatformKeyId
            );

            valueRow.ValueText = rewrapped;
            session.ProcessedRecords++;
        }

        await context.SaveChangesAsync(ct);
        await Task.Delay(ThrottleMs, ct);

        if (session.ProcessedRecords + session.FailedRecords >= session.TotalRecords)
        {
            session.Status = MigrationSessionStatus.Completed;
            session.CompletedAt = DateTime.UtcNow;
            if (session.FailedRecords > 0)
            {
                session.ErrorMessage =
                    $"{session.FailedRecords} records failed verification during cluster rewrap.";
            }
            await context.SaveChangesAsync(ct);
        }
    }
}
