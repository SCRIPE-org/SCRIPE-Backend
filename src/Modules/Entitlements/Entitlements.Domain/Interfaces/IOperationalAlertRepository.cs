using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for <see cref="OperationalAlert"/> — dead-letter table for events requiring human review.
/// </summary>
public interface IOperationalAlertRepository
{
    /// <summary>Persist a new operational alert (and queue ops email via outbox).</summary>
    Task AddAsync(OperationalAlert alert, CancellationToken ct = default);

    /// <summary>Load alert by primary key.</summary>
    Task<OperationalAlert?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Load paginated open alerts for the admin panel.</summary>
    Task<(IReadOnlyList<OperationalAlert> Items, int TotalCount)> GetOpenAsync(
        int page,
        int pageSize,
        string? typeFilter,
        CancellationToken ct = default
    );

    /// <summary>Save changes (acknowledge / resolve transitions).</summary>
    Task UpdateAsync(OperationalAlert alert, CancellationToken ct = default);
}
