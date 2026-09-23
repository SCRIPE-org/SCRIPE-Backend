using Core.Infrastructure.BackgroundJobs;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.BackgroundJobs;

/// <summary>
/// Background job that performs zero-downtime, cursor-batched ciphertext rewraps
/// across key rotation migration sessions without table locks.
/// </summary>
[JobOwnership("CustomFields")]
public class TenantKeyRewrapJob(
    CustomFieldsDbContext context,
    IFieldEncryptionService encryptionService,
    ILogger<TenantKeyRewrapJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "custom-fields-tenant-key-rewrap";
    public string CronExpression => "*/1 * * * *"; // Every minute

    private const int BatchSize = 100;
    private const int ThrottleMs = 25;

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var session = await context.CustomFieldMigrationSessions
            .IgnoreQueryFilters()
            .Where(s => s.Status == MigrationSessionStatus.Pending || s.Status == MigrationSessionStatus.Running)
            .OrderBy(s => s.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (session is null) return;

        if (session.Status == MigrationSessionStatus.Pending)
        {
            session.Status = MigrationSessionStatus.Running;
            session.StartedAt ??= DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
        }

        try
        {
            await ProcessRewrapBatchAsync(session, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Rewrap migration session {SessionId} failed.", session.Id);
            session.Status = MigrationSessionStatus.Failed;
            session.ErrorMessage = ex.Message;
            session.CompletedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(ct);
        }
    }

    private async Task ProcessRewrapBatchAsync(CustomFieldMigrationSession session, CancellationToken ct)
    {
        var tenantKey = session.TenantId.HasValue
            ? await context.CustomFieldTenantEncryptionKeys
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(k => k.TenantId == session.TenantId.Value, ct)
            : null;

        var rawSecret = tenantKey != null && !string.IsNullOrEmpty(tenantKey.EncryptedTenantSecret)
            ? encryptionService.DecryptTenantSecret(tenantKey.EncryptedTenantSecret, session.ToPlatformKeyId)
            : null;

        var query = context.EntityFieldValues
            .IgnoreQueryFilters()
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
            if (ct.IsCancellationRequested) return;

            if (!encryptionService.IsEncrypted(valueRow.ValueText))
            {
                session.ProcessedRecords++;
                continue;
            }

            var currentKeyId = encryptionService.ParsePlatformKeyId(valueRow.ValueText!);
            var currentTenantVer = encryptionService.ParseTenantKeyVersion(valueRow.ValueText!);

            if (currentKeyId == session.ToPlatformKeyId && currentTenantVer == session.ToTenantVersion)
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
                rawSecret);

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
                rawSecret);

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
                session.ErrorMessage = $"{session.FailedRecords} records failed verification during rewrap.";
            }
            await context.SaveChangesAsync(ct);
        }
    }
}
