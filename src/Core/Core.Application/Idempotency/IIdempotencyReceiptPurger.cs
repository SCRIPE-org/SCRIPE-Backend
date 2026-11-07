namespace Core.Application.Idempotency;

/// <summary>
/// Inversion of Control interface allowing schema-isolated modules (e.g. CRM, Venue, Identity)
/// to register their receipt purge logic without Core taking dependencies on module DbContexts.
/// </summary>
public interface IIdempotencyReceiptPurger
{
    /// <summary>
    /// Distinct module name owning the receipt schema (e.g. "CRM", "Venue").
    /// </summary>
    string ModuleName { get; }

    /// <summary>
    /// Purges expired idempotency receipts older than the specified cutoff timestamp.
    /// </summary>
    Task<int> PurgeExpiredReceiptsAsync(DateTime cutoffUtc, CancellationToken ct = default);
}
