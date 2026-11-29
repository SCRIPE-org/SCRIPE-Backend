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
    /// Processes a single batch of records for a tenant-specific rewrap migration session.
    /// </summary>
    private async Task ProcessTenantRewrapBatchAsync(
        CustomFieldMigrationSession session,
        CancellationToken ct
    )
    {
        var tenantKey = session.TenantId.HasValue
            ? await context
                .CustomFieldTenantEncryptionKeys.IgnoreQueryFilters()
                .FirstOrDefaultAsync(k => k.TenantId == session.TenantId.Value, ct)
            : null;

        var rawSecret =
            tenantKey != null && !string.IsNullOrEmpty(tenantKey.EncryptedTenantSecret)
                ? encryptionService.DecryptTenantSecret(
                    tenantKey.EncryptedTenantSecret,
                    session.ToPlatformKeyId
                )
                : null;

        var query = context
            .EntityFieldValues.IgnoreQueryFilters()
            .Where(v => v.TenantId == session.TenantId && v.ValueText != null && v.ValueText != "");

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
            var currentTenantVer = encryptionService.ParseTenantKeyVersion(valueRow.ValueText!);

            if (
                currentKeyId == session.ToPlatformKeyId
                && currentTenantVer == session.ToTenantVersion
            )
            {
                session.ProcessedRecords++;
                continue;
            }

            var decrypted = encryptionService.Decrypt(
                valueRow.ValueText!,
                valueRow.TenantId ?? Guid.Empty,
                session.TenantCode,
                valueRow.OwnerEntityId,
                valueRow.FieldDefinitionId,
                rawSecret
            );

            if (decrypted == "[ENCRYPTED_VALUE_UNREADABLE]" || decrypted == "[KEY_DECOMMISSIONED]")
            {
                session.FailedRecords++;
                continue;
            }

            var rewrapped = encryptionService.Encrypt(
                decrypted,
                valueRow.TenantId ?? Guid.Empty,
                session.TenantCode,
                valueRow.OwnerEntityId,
                valueRow.FieldDefinitionId,
                session.ToTenantVersion,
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
                    $"{session.FailedRecords} records failed verification during rewrap.";
            }
            await context.SaveChangesAsync(ct);
        }
    }
}
