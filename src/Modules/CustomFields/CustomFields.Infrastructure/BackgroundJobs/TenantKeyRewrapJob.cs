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
/// across key rotation migration sessions (both tenant-specific and cluster-wide) without table locks.
/// </summary>
[JobOwnership("CustomFields")]
public partial class TenantKeyRewrapJob(
    CustomFieldsDbContext context,
    IFieldEncryptionService encryptionService,
    ILogger<TenantKeyRewrapJob> logger
) : IAutoRegisteredJob
{
    /// <summary>Unique background job identifier.</summary>
    public string JobId => "custom-fields-tenant-key-rewrap";

    /// <summary>Recurring execution cron schedule (every minute).</summary>
    public string CronExpression => "*/1 * * * *";

    private const int BatchSize = 100;
    private const int ThrottleMs = 25;

    /// <summary>
    /// Executes the background rewrap job, picking up the next pending or running migration session.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        try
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
            if (session.TenantId.HasValue)
            {
                await ProcessTenantRewrapBatchAsync(session, ct);
            }
            else
            {
                await ProcessClusterRewrapBatchAsync(session, ct);
            }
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
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Rewrap migration check encountered non-fatal error: {Message}", ex.Message);
        }
    }
}
