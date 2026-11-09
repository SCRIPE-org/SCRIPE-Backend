using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Pending Signup Session Repository component within the identity, billing, or system layers.
/// </summary>
public class PendingSignupSessionRepository
    : Repository<PendingSignupSession, Guid>,
        IPendingSignupSessionRepository
{
    public PendingSignupSessionRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<PendingSignupSession?> GetBySessionIdAsync(
        string sessionId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable().FirstOrDefaultAsync(s => s.SessionId == sessionId, ct);
    }

    public async Task<IReadOnlyList<PendingSignupSession>> GetExpiredAsync(
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(s =>
                (s.Status == "Pending" || s.Status == "CheckoutCreated")
                && s.ExpiresAt < DateTime.UtcNow
            )
            .ToListAsync(ct);
    }

    public async Task<int> CountExpiredAsync(CancellationToken ct = default)
    {
        return await AsQueryable()
            .AsNoTracking()
            .CountAsync(
                s =>
                    (s.Status == "Pending" || s.Status == "CheckoutCreated")
                    && s.ExpiresAt < DateTime.UtcNow,
                ct
            );
    }

    public async Task<IReadOnlyList<PendingSignupSession>> GetAwaitingCheckoutReadBackAsync(
        DateTime cutoffUtc,
        int take,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(s =>
                (s.Status == "Pending" || s.Status == "CheckoutCreated")
                && s.SessionId != string.Empty
                && s.ExpiresAt >= DateTime.UtcNow
                && (s.ModifiedAt ?? s.CreatedAt) < cutoffUtc
            )
            .OrderBy(s => s.CreatedAt)
            .Take(Math.Clamp(take, 1, 500))
            .ToListAsync(ct);
    }

    public async Task<int> CountAwaitingCheckoutReadBackAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .AsNoTracking()
            .CountAsync(
                s =>
                    (s.Status == "Pending" || s.Status == "CheckoutCreated")
                    && s.SessionId != string.Empty
                    && s.ExpiresAt >= DateTime.UtcNow
                    && (s.ModifiedAt ?? s.CreatedAt) < cutoffUtc,
                ct
            );
    }

    public async Task<IReadOnlyList<PendingSignupSession>> GetStaleProcessingAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(s => s.Status == "Processing" && (s.ModifiedAt ?? s.CreatedAt) < cutoffUtc)
            .ToListAsync(ct);
    }

    public async Task<int> CountStaleProcessingAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .AsNoTracking()
            .CountAsync(
                s => s.Status == "Processing" && (s.ModifiedAt ?? s.CreatedAt) < cutoffUtc,
                ct
            );
    }

    public async Task<IReadOnlyList<PendingSignupSession>> GetRecoveryPendingAsync(
        DateTime cutoffUtc,
        int take,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(s =>
                s.Status == "RecoveryPending"
                && s.SessionId != string.Empty
                && (s.ModifiedAt ?? s.CreatedAt) < cutoffUtc
            )
            .OrderBy(s => s.ModifiedAt ?? s.CreatedAt)
            .Take(Math.Clamp(take, 1, 500))
            .ToListAsync(ct);
    }

    public async Task<int> CountRecoveryPendingAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .AsNoTracking()
            .CountAsync(
                s =>
                    s.Status == "RecoveryPending"
                    && s.SessionId != string.Empty
                    && (s.ModifiedAt ?? s.CreatedAt) < cutoffUtc,
                ct
            );
    }
}
