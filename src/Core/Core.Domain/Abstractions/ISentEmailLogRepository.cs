using Core.Domain.Entities;

namespace Core.Domain.Abstractions;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling sent email log repository actions.
/// </summary>
public interface ISentEmailLogRepository
{
    /// <summary>
    /// Add a new sent email log entry.
    /// </summary>
    Task AddAsync(SentEmailLog log, CancellationToken ct = default);

    /// <summary>
    /// Get paginated list of sent emails, most recent first.
    /// Supports optional search (by To/Subject), status filter, and date range.
    /// </summary>
    Task<(IReadOnlyList<SentEmailLog> Items, int Total)> GetAllAsync(
        int page,
        int pageSize,
        string? search = null,
        string? status = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Update an existing log entry (e.g., mark as sent/failed).
    /// </summary>
    Task UpdateAsync(SentEmailLog log, CancellationToken ct = default);

    /// <summary>
    /// Get a single email log by ID.
    /// </summary>
    Task<SentEmailLog?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Delete (soft-delete) an email log entry.
    /// </summary>
    Task DeleteAsync(SentEmailLog log, CancellationToken ct = default);

    /// <summary>
    /// Get pending emails that are due to be sent (ScheduledAt &lt;= now).
    /// </summary>
    Task<IReadOnlyList<SentEmailLog>> GetPendingEmailsDueAsync(
        DateTime now,
        int batchSize,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get email statistics — counts grouped by status.
    /// Keys: "Sent", "Failed", "Pending", "Cancelled", "SentToday", "SentThisWeek", "SentThisMonth"
    /// </summary>
    Task<Dictionary<string, int>> GetStatisticsAsync(CancellationToken ct = default);

    /// <summary>
    /// Count matching email log entries.
    /// </summary>
    Task<int> CountAsync(
        System.Linq.Expressions.Expression<Func<SentEmailLog, bool>> predicate,
        CancellationToken ct = default
    );

    /// <summary>
    /// Persist pending changes to the store that owns <see cref="SentEmailLog"/>.
    /// Callers outside the owning module cannot resolve that module's unit of work, and the
    /// ambient <c>IUnitOfWork</c> is bound to a different DbContext — so a delivery-status
    /// write made through this repository is only durable via this method. Without it the
    /// row stays Pending and the recurring send job redelivers it every cycle.
    /// </summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}
