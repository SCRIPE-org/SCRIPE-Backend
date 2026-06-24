using Core.Domain.Enums;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling recurring billing attempt repository actions.
/// </summary>
public interface IRecurringBillingAttemptRepository
{
    Task<RecurringBillingAttempt?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default);

    Task<IReadOnlyList<RecurringBillingAttempt>> GetUnresolvedAsync(
        PaymentGatewayType gateway,
        DateTime olderThanUtc,
        int take,
        CancellationToken ct = default);

    Task<int> CountRequiresReviewAsync(
        PaymentGatewayType gateway,
        CancellationToken ct = default);

    Task AddAsync(RecurringBillingAttempt attempt, CancellationToken ct = default);
}
