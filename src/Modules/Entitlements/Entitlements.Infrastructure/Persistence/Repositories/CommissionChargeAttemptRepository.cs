using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>EF Core persistence for durable commission charge attempts.</summary>
/// <summary>
/// Represents the CommissionChargeAttemptRepository type.
/// </summary>
public sealed class CommissionChargeAttemptRepository(EntitlementsDbContext db)
    : ICommissionChargeAttemptRepository
{
    /// <inheritdoc />
    public Task<CommissionChargeAttempt?> GetLatestAsync(
        Guid commissionInvoiceId,
        CancellationToken ct = default
    ) =>
        db
            .CommissionChargeAttempts.IgnoreQueryFilters()
            .Where(x => x.CommissionInvoiceId == commissionInvoiceId && !x.IsDeleted)
            .OrderByDescending(x => x.Sequence)
            .FirstOrDefaultAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<CommissionChargeAttempt>> GetUnresolvedAsync(
        DateTime olderThanUtc,
        int take,
        CancellationToken ct = default
    ) =>
        await db
            .CommissionChargeAttempts.IgnoreQueryFilters()
            .Where(x =>
                !x.IsDeleted
                && (
                    x.Status == CommissionChargeAttemptStatus.Charging
                    || x.Status == CommissionChargeAttemptStatus.RequiresReview
                )
                && (x.ChargeStartedAt ?? x.CreatedAt) <= olderThanUtc
            )
            .OrderBy(x => x.ChargeStartedAt ?? x.CreatedAt)
            .Take(Math.Clamp(take, 1, 500))
            .ToListAsync(ct);

    /// <inheritdoc />
    public Task AddAsync(CommissionChargeAttempt attempt, CancellationToken ct = default) =>
        db.CommissionChargeAttempts.AddAsync(attempt, ct).AsTask();
}
