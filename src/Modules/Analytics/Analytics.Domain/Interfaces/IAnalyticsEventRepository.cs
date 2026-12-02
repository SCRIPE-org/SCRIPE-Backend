using Analytics.Domain.Entities;
using Core.Domain.Abstractions;

namespace Analytics.Domain.Interfaces;

/// <summary>
/// Append-only repository over the analytics event stream. All queries run under
/// the AnalyticsDbContext global tenant filter, so results are scoped to the
/// active tenant automatically.
/// </summary>
public interface IAnalyticsEventRepository : IRepository<AnalyticsEvent, Guid>
{
    /// <summary>
    /// Find an already-stored event for the current tenant by idempotency key,
    /// or null when none exists. Used to make recording idempotent.
    /// </summary>
    Task<AnalyticsEvent?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a paginated slice of the event stream, most recent first, optionally
    /// filtered by event name.
    /// </summary>
    Task<(IReadOnlyList<AnalyticsEvent> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? eventName = null,
        CancellationToken ct = default
    );
}
