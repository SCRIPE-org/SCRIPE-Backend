using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>Persists durable commission charge attempts for recovery and deduplication.</summary>
/// <summary>
/// Represents the ICommissionChargeAttemptRepository type.
/// </summary>
public interface ICommissionChargeAttemptRepository
{
    /// <summary>Gets latest tracked attempt for an invoice across tenant query filters.</summary>
    Task<CommissionChargeAttempt?> GetLatestAsync(
        Guid commissionInvoiceId,
        CancellationToken ct = default
    );

    /// <summary>Gets bounded unresolved attempts old enough for reconciliation.</summary>
    Task<IReadOnlyList<CommissionChargeAttempt>> GetUnresolvedAsync(
        DateTime olderThanUtc,
        int take,
        CancellationToken ct = default
    );

    /// <summary>Adds an attempt to current unit of work.</summary>
    Task AddAsync(CommissionChargeAttempt attempt, CancellationToken ct = default);
}
