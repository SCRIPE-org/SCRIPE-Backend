using Analytics.Application.Abstractions;
using Analytics.Domain.Entities;
using Analytics.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Oracle.ManagedDataAccess.Client;

namespace Analytics.Infrastructure.Recording;

/// <summary>
/// Default <see cref="IAnalyticsRecorder"/>: appends a metric event to the
/// tenant-scoped, append-only store and folds it into the daily operational
/// projection in a single transaction (one <c>SaveChangesAsync</c>). Recording
/// is idempotent when an idempotency key is supplied.
/// </summary>
public sealed class AnalyticsRecorder : IAnalyticsRecorder
{
    private readonly IAnalyticsEventRepository _events;
    private readonly IAnalyticsDailyMetricRepository _metrics;
    private readonly IAnalyticsUnitOfWork _unitOfWork;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<AnalyticsRecorder> _logger;

    public AnalyticsRecorder(
        IAnalyticsEventRepository events,
        IAnalyticsDailyMetricRepository metrics,
        IAnalyticsUnitOfWork unitOfWork,
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<AnalyticsRecorder> logger
    )
    {
        _events = events;
        _metrics = metrics;
        _unitOfWork = unitOfWork;
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result<Guid>> RecordAsync(
        RecordAnalyticsEvent evt,
        CancellationToken ct = default
    )
    {
        // Fail closed (D-25/R-07): every analytics event is tenant-owned under the
        // caller's effective tenant (ContextTenantId when a system admin is acting
        // under a drill-down, otherwise their home TenantId). The current contract
        // gives callers no way to request a deliberately system-owned (null-tenant)
        // event, so a missing effective tenant is always rejected rather than
        // silently written as a null-tenant row.
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                _l["analytics.tenantContextRequired"]
            );
        }

        if (string.IsNullOrWhiteSpace(evt.EventName))
        {
            return Error.Validation(ErrorCodes.Required, _l["analytics.eventNameRequired"]);
        }

        if (string.IsNullOrWhiteSpace(evt.SourceModule))
        {
            return Error.Validation(ErrorCodes.Required, _l["analytics.sourceModuleRequired"]);
        }

        // If the event is about a host entity, its subject key must be a registered
        // cross-module entity-type key (same contract as WorkManagement owners).
        if (
            !string.IsNullOrWhiteSpace(evt.SubjectEntityTypeKey)
            && !_entityTypes.IsRegistered(evt.SubjectEntityTypeKey)
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["analytics.unknownEntityType", new { key = evt.SubjectEntityTypeKey }]
            );
        }

        // Idempotency: a repeated emit with the same per-tenant key collapses to the
        // already-stored event (the projection was folded on the first write).
        if (!string.IsNullOrWhiteSpace(evt.IdempotencyKey))
        {
            var existing = await _events.GetByIdempotencyKeyAsync(evt.IdempotencyKey, ct);
            if (existing is not null)
            {
                return existing.Id;
            }
        }

        var occurredAt = evt.OccurredAt ?? DateTime.UtcNow;

        var entity = new AnalyticsEvent
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            EventName = evt.EventName,
            SchemaVersion = evt.SchemaVersion < 1 ? 1 : evt.SchemaVersion,
            SourceModule = evt.SourceModule,
            SubjectEntityTypeKey = evt.SubjectEntityTypeKey,
            SubjectEntityId = evt.SubjectEntityId,
            ActorId = evt.ActorId,
            CorrelationId = evt.CorrelationId,
            Value = evt.Value,
            Unit = evt.Unit,
            PayloadJson = evt.PayloadJson,
            OccurredAt = occurredAt,
            IdempotencyKey = evt.IdempotencyKey,
            IsActive = true,
        };

        await _events.AddAsync(entity, ct);

        await FoldIntoDailyProjectionAsync(entity, ct);

        // Single transaction: the event and its projection update commit together.
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException dbEx) when (IsUniqueConstraintViolation(dbEx))
        {
            return await RecoverFromConcurrentWriteAsync(evt, dbEx, ct);
        }

        return entity.Id;
    }

    /// <summary>
    /// Two benign, code-proven races can surface here as a unique-constraint violation
    /// on <c>SaveChangesAsync</c> (Analytics forensic audit §2/§3):
    /// <list type="bullet">
    /// <item>a concurrent <see cref="RecordAsync"/> call carrying the same
    /// <see cref="RecordAnalyticsEvent.IdempotencyKey"/> committed between our lookup
    /// above and our insert — the (TenantId, IdempotencyKey) index is now a filtered
    /// unique index, not just a lookup index; or</item>
    /// <item>a concurrent call for the same (TenantId, EventName, BucketDateUtc) created
    /// today's daily-projection bucket between <see cref="FoldIntoDailyProjectionAsync"/>'s
    /// read and this <c>SaveChangesAsync</c> — the bucket's own unique index.</item>
    /// </list>
    /// Per D-25 ("a missed analytics event has no correctness or tenant-isolation
    /// consequence", <see cref="IAnalyticsRecorder"/>), neither is allowed to propagate
    /// into the calling module's own operation/transaction — this degrades gracefully
    /// instead, the same contract <see cref="NoOpAnalyticsRecorder"/> already promises.
    /// </summary>
    private async Task<Result<Guid>> RecoverFromConcurrentWriteAsync(
        RecordAnalyticsEvent evt,
        DbUpdateException dbEx,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(evt.IdempotencyKey))
        {
            var existing = await _events.GetByIdempotencyKeyAsync(evt.IdempotencyKey, ct);
            if (existing is not null)
            {
                // Idempotency-key race: the concurrent winner's row is the canonical
                // one — same outcome as the sequential idempotent-hit path above.
                return existing.Id;
            }
        }

        // Daily-bucket race (or an idempotency race whose winner row isn't visible to
        // this read yet): the event this call tried to record was not persisted — the
        // whole SaveChanges batch (event insert + projection fold) rolled back
        // together. Recording is best-effort; log and report a degraded, non-persisted
        // id rather than failing the caller's own transaction/operation.
        _logger.LogWarning(
            dbEx,
            "Analytics event {EventName} (source {SourceModule}) was not recorded: a "
                + "concurrent write collided with it (idempotency-key or daily-bucket race). "
                + "The caller's own operation is unaffected.",
            evt.EventName,
            evt.SourceModule
        );

        return Guid.Empty;
    }

    /// <summary>
    /// Only the two known races documented by <see cref="RecoverFromConcurrentWriteAsync"/>
    /// are ignorable. A different unique index can signal a real Analytics invariant
    /// violation and must not be silently converted into a telemetry drop.
    /// </summary>
    private static bool IsUniqueConstraintViolation(DbUpdateException dbEx)
    {
        var expectedNames = new[]
        {
            "IX_analytics_events_tenant_id_idempotency_key",
            "IX_AnalyticsEvents_TenantId_IdempotencyKey",
            "IX_ANALYTICS_EVENTS_TENANT_ID_IDEMPOTENCY_KEY",
            "IX_analytics_daily_metrics_tenant_id_event_name_bucket_date_utc",
            "IX_AnalyticsDailyMetrics_TenantId_EventName_BucketDateUtc",
            "IX_ANALYTICS_DAILY_METRICS_TENANT_ID_EVENT_NAME_BUCKET_DATE_UTC",
        };

        for (
            var current = dbEx.InnerException;
            current is not null;
            current = current.InnerException
        )
        {
            if (current is PostgresException postgres)
            {
                if (postgres.SqlState != PostgresErrorCodes.UniqueViolation)
                    continue;

                return expectedNames.Contains(
                    postgres.ConstraintName,
                    StringComparer.OrdinalIgnoreCase
                );
            }

            if (current is SqlException sqlServer)
            {
                return (sqlServer.Number is 2601 or 2627)
                    && expectedNames.Any(name =>
                        sqlServer.Message.Contains(name, StringComparison.OrdinalIgnoreCase)
                    );
            }

            if (current is OracleException oracle)
            {
                return oracle.Number == 1
                    && expectedNames.Any(name =>
                        oracle.Message.Contains(name, StringComparison.OrdinalIgnoreCase)
                    );
            }
        }

        return false;
    }

    /// <summary>
    /// Read-or-create the (tenant, event name, UTC day) bucket and fold the event
    /// into its running aggregates.
    /// </summary>
    private async Task FoldIntoDailyProjectionAsync(AnalyticsEvent evt, CancellationToken ct)
    {
        var bucketDate = evt.OccurredAt.Date; // UTC day (OccurredAt is UTC)

        var bucket = await _metrics.GetBucketAsync(evt.EventName, bucketDate, ct);

        if (bucket is null)
        {
            bucket = new AnalyticsDailyMetric
            {
                Id = Guid.NewGuid(),
                TenantId = evt.TenantId,
                EventName = evt.EventName,
                BucketDateUtc = bucketDate,
                Count = 1,
                ValueSum = evt.Value ?? 0m,
                ValueMin = evt.Value,
                ValueMax = evt.Value,
                LastEventAt = evt.OccurredAt,
                IsActive = true,
            };
            await _metrics.AddAsync(bucket, ct);
            return;
        }

        bucket.Count += 1;
        if (evt.Value is decimal v)
        {
            bucket.ValueSum += v;
            bucket.ValueMin = bucket.ValueMin is null ? v : Math.Min(bucket.ValueMin.Value, v);
            bucket.ValueMax = bucket.ValueMax is null ? v : Math.Max(bucket.ValueMax.Value, v);
        }
        if (evt.OccurredAt > bucket.LastEventAt)
        {
            bucket.LastEventAt = evt.OccurredAt;
        }

        _metrics.Update(bucket);
    }
}
