using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository providing atomic SQL verification-attempt increments and single-use
/// consumption for <see cref="PasswordResetToken"/> records across PostgreSQL, SQL Server, and Oracle.
/// </summary>
public sealed class PasswordResetTokenRepository : IPasswordResetTokenRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="PasswordResetTokenRepository"/>.
    /// </summary>
    public PasswordResetTokenRepository(IdentityDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task AddAsync(PasswordResetToken token, CancellationToken ct = default)
    {
        await _context.PasswordResetTokens.AddAsync(token, ct);
    }

    /// <inheritdoc />
    public async Task<PasswordResetToken?> FindByTokenHashAsync(
        string tokenHash,
        string purpose,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(FindByTokenHashAsync));
        return await _context
            .PasswordResetTokens.AsNoTracking()
            .Where(t => !t.IsDeleted && t.TokenHash == tokenHash && t.Purpose == purpose)
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<PasswordResetToken?> FindByEmailAndTokenHashAsync(
        string normalizedEmail,
        string tokenHash,
        string purpose,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(FindByEmailAndTokenHashAsync));
        var email = normalizedEmail.Trim().ToLowerInvariant();
        return await _context
            .PasswordResetTokens.AsNoTracking()
            .Where(t =>
                !t.IsDeleted
                && t.NormalizedEmail == email
                && t.TokenHash == tokenHash
                && t.Purpose == purpose
            )
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<int> CountRecentByEmailAsync(
        string normalizedEmail,
        string purpose,
        DateTime sinceUtc,
        Guid? scopedTenantId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(CountRecentByEmailAsync));
        var email = normalizedEmail.Trim().ToLowerInvariant();
        var query = _context
            .PasswordResetTokens.AsNoTracking()
            .Where(t =>
                !t.IsDeleted
                && t.NormalizedEmail == email
                && t.Purpose == purpose
                && t.CreatedAt >= sinceUtc
            );

        if (scopedTenantId.HasValue)
        {
            query = query.Where(t => t.ScopedTenantId == scopedTenantId.Value);
        }

        return await query.CountAsync(ct);
    }

    /// <inheritdoc />
    public async Task<bool> TryIncrementFailedAttemptsAsync(
        Guid tokenId,
        int maxAttempts = PasswordResetToken.MaxVerificationAttempts,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(TryIncrementFailedAttemptsAsync));
        var now = DateTime.UtcNow;
        if (IsInMemoryProvider())
        {
            var token = await _context.PasswordResetTokens.FirstOrDefaultAsync(
                t =>
                    t.Id == tokenId
                    && !t.IsDeleted
                    && !t.IsConsumed
                    && t.FailedAttempts < maxAttempts,
                ct
            );
            if (token is null)
                return false;

            token.FailedAttempts += 1;
            token.ModifiedAt = now;
            await _context.SaveChangesAsync(ct);
            return true;
        }

        var changed = await _context
            .PasswordResetTokens.Where(t =>
                t.Id == tokenId && !t.IsDeleted && !t.IsConsumed && t.FailedAttempts < maxAttempts
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(t => t.FailedAttempts, t => t.FailedAttempts + 1)
                        .SetProperty(t => t.ModifiedAt, now),
                ct
            );

        return changed == 1;
    }

    /// <inheritdoc />
    public async Task<bool> TryConsumeAsync(
        Guid tokenId,
        DateTime utcNow,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(TryConsumeAsync));
        if (IsInMemoryProvider())
        {
            var token = await _context.PasswordResetTokens.FirstOrDefaultAsync(
                t =>
                    t.Id == tokenId
                    && !t.IsDeleted
                    && !t.IsConsumed
                    && t.ExpiresAt > utcNow
                    && t.FailedAttempts < PasswordResetToken.MaxVerificationAttempts,
                ct
            );
            if (token is null)
                return false;

            token.IsConsumed = true;
            token.ConsumedAt = utcNow;
            token.ModifiedAt = utcNow;
            await _context.SaveChangesAsync(ct);
            return true;
        }

        var changed = await _context
            .PasswordResetTokens.Where(t =>
                t.Id == tokenId
                && !t.IsDeleted
                && !t.IsConsumed
                && t.ExpiresAt > utcNow
                && t.FailedAttempts < PasswordResetToken.MaxVerificationAttempts
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(t => t.IsConsumed, true)
                        .SetProperty(t => t.ConsumedAt, utcNow)
                        .SetProperty(t => t.ModifiedAt, utcNow),
                ct
            );

        return changed == 1;
    }

    /// <inheritdoc />
    public async Task InvalidateActiveByEmailAsync(
        string normalizedEmail,
        string purpose,
        DateTime utcNow,
        Guid? scopedTenantId = null,
        CancellationToken ct = default
    )
    {
        using var _ = BeginPreAuth(nameof(InvalidateActiveByEmailAsync));
        var email = normalizedEmail.Trim().ToLowerInvariant();
        var query = _context.PasswordResetTokens.Where(t =>
            !t.IsDeleted && t.NormalizedEmail == email && t.Purpose == purpose && !t.IsConsumed
        );

        if (scopedTenantId.HasValue)
        {
            query = query.Where(t => t.ScopedTenantId == scopedTenantId.Value);
        }

        if (IsInMemoryProvider())
        {
            var rows = await query.ToListAsync(ct);
            foreach (var row in rows)
            {
                row.IsConsumed = true;
                row.ConsumedAt = utcNow;
                row.ModifiedAt = utcNow;
            }
            if (rows.Count > 0)
            {
                await _context.SaveChangesAsync(ct);
            }
            return;
        }

        await query.ExecuteUpdateAsync(
            setters =>
                setters
                    .SetProperty(t => t.IsConsumed, true)
                    .SetProperty(t => t.ConsumedAt, utcNow)
                    .SetProperty(t => t.ModifiedAt, utcNow),
            ct
        );
    }

    private bool IsInMemoryProvider() =>
        string.Equals(
            _context.Database.ProviderName,
            "Microsoft.EntityFrameworkCore.InMemory",
            StringComparison.Ordinal
        );

    private static IDisposable BeginPreAuth(string operation) =>
        RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            $"PasswordResetTokenRepository.{operation}"
        );
}
