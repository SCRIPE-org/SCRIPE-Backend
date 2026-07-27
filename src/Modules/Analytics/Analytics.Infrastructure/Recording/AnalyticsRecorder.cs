using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Analytics.Application.Abstractions;
using Analytics.Domain.Entities;
using Analytics.Domain.Interfaces;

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

    public AnalyticsRecorder(
        IAnalyticsEventRepository events,
        IAnalyticsDailyMetricRepository metrics,
        IAnalyticsUnitOfWork unitOfWork,
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _events = events;
        _metrics = metrics;
        _unitOfWork = unitOfWork;
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<Guid>> RecordAsync(RecordAnalyticsEvent evt, CancellationToken ct = default)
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
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["analytics.tenantContextRequired"]);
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
        if (!string.IsNullOrWhiteSpace(evt.SubjectEntityTypeKey)
            && !_entityTypes.IsRegistered(evt.SubjectEntityTypeKey))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["analytics.unknownEntityType", new { key = evt.SubjectEntityTypeKey }]);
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
        await _unitOfWork.SaveChangesAsync(ct);

        return entity.Id;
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
