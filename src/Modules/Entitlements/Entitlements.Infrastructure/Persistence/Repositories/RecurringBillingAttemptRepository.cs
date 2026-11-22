using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Recurring Billing Attempt Repository component within the identity, billing, or system layers.
/// </summary>
public sealed class RecurringBillingAttemptRepository(EntitlementsDbContext db)
    : IRecurringBillingAttemptRepository
{
    public Task<RecurringBillingAttempt?> GetByIdempotencyKeyAsync(
        string key,
        CancellationToken ct = default
    ) =>
        db
            .RecurringBillingAttempts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.IdempotencyKey == key && !x.IsDeleted, ct);

    public async Task<IReadOnlyList<RecurringBillingAttempt>> GetUnresolvedAsync(
        PaymentGatewayType gateway,
        DateTime olderThanUtc,
        int take,
        CancellationToken ct = default
    ) =>
        await db
            .RecurringBillingAttempts.IgnoreQueryFilters()
            .Where(x =>
                !x.IsDeleted
                && x.Gateway == gateway
                && (
                    x.Status == RecurringBillingAttemptStatus.Charging
                    || x.Status == RecurringBillingAttemptStatus.RequiresReview
                )
                && (x.ChargeStartedAt ?? x.CreatedAt) <= olderThanUtc
            )
            .OrderBy(x => x.ChargeStartedAt ?? x.CreatedAt)
            .Take(Math.Clamp(take, 1, 500))
            .ToListAsync(ct);

    public Task<int> CountRequiresReviewAsync(
        PaymentGatewayType gateway,
        CancellationToken ct = default
    ) =>
        db
            .RecurringBillingAttempts.IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(
                x =>
                    !x.IsDeleted
                    && x.Gateway == gateway
                    && x.Status == RecurringBillingAttemptStatus.RequiresReview,
                ct
            );

    public Task AddAsync(RecurringBillingAttempt attempt, CancellationToken ct = default) =>
        db.RecurringBillingAttempts.AddAsync(attempt, ct).AsTask();
}
