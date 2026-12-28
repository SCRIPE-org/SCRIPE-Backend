using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for <see cref="SignupSession"/> — ephemeral signup sessions.
///
/// AtomicConsumeAsync uses a single conditional update
/// to guarantee single-use without a read-then-update TOCTOU race
/// across all three database providers (G16).
/// </summary>
public class SignupSessionRepository : ISignupSessionRepository
{
    private readonly IdentityDbContext _db;

    /// <summary>
    /// Initializes a new instance of <see cref="SignupSessionRepository"/>.
    /// </summary>
    public SignupSessionRepository(IdentityDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task AddAsync(SignupSession session, CancellationToken ct = default)
    {
        await _db.SignupSessions.AddAsync(session, ct);
    }

    /// <inheritdoc />
    public async Task<SignupSession?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "SignupSessionRepository.GetById"
        );
        return await _db
            .SignupSessions.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => !s.IsDeleted && s.Id == id, ct);
    }

    /// <inheritdoc />
    public async Task<SignupSession?> GetByRefAsync(
        string sessionRef,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "SignupSessionRepository.GetByRef"
        );
        return await _db
            .SignupSessions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => !s.IsDeleted && s.Ref == sessionRef, ct);
    }

    /// <inheritdoc />
    public async Task<SignupSession?> GetByCheckoutSessionIdAsync(
        string stripeCheckoutSessionId,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "SignupSessionRepository.GetByCheckoutSessionId"
        );
        return await _db
            .SignupSessions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                s => !s.IsDeleted && s.ActiveCheckoutSessionId == stripeCheckoutSessionId,
                ct
            );
    }

    // IgnoreQueryFilters: these three queries back hourly reaper/cleanup jobs that run in a
    // background DI scope with no HttpContext. ICurrentUser.TenantId always resolves to null
    // there, so IdentityDbContext's tenant global filter would otherwise silently restrict
    // results to TenantId == null sessions only, missing every real tenant's stale/terminal
    // signup sessions. These sweeps are intentionally system-wide across all tenants.

    /// <inheritdoc />
    public async Task<IReadOnlyList<SignupSession>> GetStaleAwaitingPaymentAsync(
        DateTime olderThan,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "SignupSessionRepository.GetStaleAwaitingPayment"
        );
        return await _db
            .SignupSessions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.Status == SignupSessionStatus.AwaitingPayment && s.CreatedAt < olderThan)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SignupSession>> GetStaleByStatusAsync(
        SignupSessionStatus status,
        DateTime olderThan,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "SignupSessionRepository.GetStaleByStatus"
        );
        return await _db
            .SignupSessions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.Status == status && s.CreatedAt < olderThan)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SignupSession>> GetTerminalOlderThanAsync(
        DateTime olderThan,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "SignupSessionRepository.GetTerminalOlderThan"
        );
        var terminalStatuses = new[]
        {
            SignupSessionStatus.Consumed,
            SignupSessionStatus.Failed,
            SignupSessionStatus.Abandoned,
        };

        return await _db
            .SignupSessions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => terminalStatuses.Contains(s.Status) && s.CreatedAt < olderThan)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(SignupSession session, CancellationToken ct = default)
    {
        _db.SignupSessions.Update(session);
    }

    /// <inheritdoc />
    public async Task HardDeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "SignupSessionRepository.HardDelete"
        );
        await _db.SignupSessions.IgnoreQueryFilters().Where(s => s.Id == id).ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Atomically consume the session via a conditional UPDATE — single-use enforcement (G16).
    ///
    /// Executes:
    ///   UPDATE SignupSessions
    ///   SET Status = Consumed, UsedAt = UTC_NOW
    ///   WHERE IsDeleted = false AND Ref = @ref AND Status = Active AND UsedAt IS NULL AND ExpiresAt > UTC_NOW
    ///
    /// Uses EF Core ExecuteUpdateAsync (EF 7+) which translates to a provider-native single-round-trip UPDATE.
    /// Returns the consumed session if exactly 1 row was affected, null otherwise.
    /// </summary>
    public async Task<SignupSession?> AtomicConsumeAsync(
        string sessionRef,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "SignupSessionRepository.AtomicConsume"
        );
        var now = DateTime.UtcNow;
        var rowsAffected = await _db
            .SignupSessions.Where(s =>
                !s.IsDeleted
                && s.Ref == sessionRef
                && s.Status == SignupSessionStatus.Active
                && s.UsedAt == null
                && s.ExpiresAt > now
            )
            .ExecuteUpdateAsync(
                setters =>
                {
                    setters
                        .SetProperty(x => x.Status, SignupSessionStatus.Consumed)
                        .SetProperty(x => x.UsedAt, now);

                    // ExecuteUpdate bypasses SaveChanges. The other providers rotate in the database.
                    if (_db.Database.IsNpgsql())
                        setters.SetProperty(x => x.RowVersion, Guid.NewGuid().ToByteArray());
                },
                ct
            );

        if (rowsAffected != 1)
            return null;

        // Re-fetch the consumed row for the caller to extract TenantId etc.
        return await _db
            .SignupSessions.AsNoTracking()
            .FirstOrDefaultAsync(s => !s.IsDeleted && s.Ref == sessionRef, ct);
    }
}
