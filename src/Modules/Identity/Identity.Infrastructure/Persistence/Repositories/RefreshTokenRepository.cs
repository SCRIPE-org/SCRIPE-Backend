using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Refresh Token Repository component within the identity, billing, or system layers.
/// </summary>
public class RefreshTokenRepository : Repository<RefreshToken, Guid>, IRefreshTokenRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="RefreshTokenRepository"/>.
    /// </summary>
    public RefreshTokenRepository(IdentityDbContext context)
        : base(context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken ct = default)
    {
        using var _ = BeginPreAuth(nameof(GetByTokenAsync));
        var hashedToken = HashToken(token);
        return await AsNoTracking()
            .IgnoreQueryFilters()
            .Where(new RefreshTokenByTokenSpec(hashedToken))
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<bool> TryRevokeAsync(
        Guid tokenId,
        string reason,
        string? replacedByToken = null,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        var hashedReplacement = replacedByToken is null ? null : HashToken(replacedByToken);
        var changed = await _context
            .RefreshTokens.IgnoreQueryFilters()
            .Where(token => token.Id == tokenId && token.RevokedAt == null && token.ExpiresAt > now)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(token => token.RevokedAt, now)
                        .SetProperty(token => token.RevokedReason, reason)
                        .SetProperty(token => token.ReplacedByToken, hashedReplacement)
                        .SetProperty(token => token.ModifiedAt, now),
                ct
            );

        return changed == 1;
    }

    /// <inheritdoc />
    public async Task RevokeAllForCustomerAccountAsync(
        Guid customerAccountId,
        string? reason = null,
        CancellationToken ct = default
    )
    {
        var tokens = await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new RefreshTokenNonRevokedByCustomerAccountSpec(customerAccountId))
            .ToListAsync(ct);

        foreach (var token in tokens)
        {
            token.Revoke(reason ?? "User logout");
        }
    }

    /// <inheritdoc />
    public async Task RevokeAllForUserAsync(
        Guid userId,
        string? reason = null,
        CancellationToken ct = default
    )
    {
        var tokens = await AsQueryable()
            .IgnoreQueryFilters()
            .Where(rt =>
                (rt.UserId == userId || rt.ImpersonatorUserId == userId) && rt.RevokedAt == null
            )
            .ToListAsync(ct);

        foreach (var token in tokens)
        {
            token.Revoke(reason ?? "User logout");
        }
    }

    /// <inheritdoc />
    public async Task CleanupExpiredAsync(CancellationToken ct = default)
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "RefreshTokenRepository.CleanupExpiredAsync"
        );
        var cutoff = DateTime.UtcNow.AddDays(-30);
        var expired = await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new RefreshTokenExpiredBeforeSpec(cutoff))
            .ToListAsync(ct);

        DeleteRange(expired);
    }

    /// <inheritdoc />
    public async Task<List<RefreshToken>> GetActiveByUserIdAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .IgnoreQueryFilters()
            .Where(new RefreshTokenActiveByUserSpec(userId))
            .OrderByDescending(rt => rt.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<RefreshToken>> GetActiveTrackedByUserIdAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new RefreshTokenActiveByUserSpec(userId))
            .OrderBy(rt => rt.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<RefreshToken>> GetActiveByCustomerAccountIdAsync(
        Guid customerAccountId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .IgnoreQueryFilters()
            .Where(new RefreshTokenActiveByCustomerAccountSpec(customerAccountId))
            .OrderByDescending(rt => rt.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<RefreshToken>> GetActiveTrackedByCustomerAccountIdAsync(
        Guid customerAccountId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new RefreshTokenActiveByCustomerAccountSpec(customerAccountId))
            .OrderBy(rt => rt.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task RevokeAllExceptAsync(
        Guid userId,
        string exceptToken,
        string reason,
        CancellationToken ct = default
    )
    {
        var hashedToken = HashToken(exceptToken);
        var tokens = await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new RefreshTokenNonRevokedByUserSpec(userId))
            .Where(rt => rt.Token != hashedToken)
            .ToListAsync(ct);

        foreach (var token in tokens)
        {
            token.Revoke(reason);
        }
    }

    /// <inheritdoc />
    public async Task RevokeAllExceptForCustomerAccountAsync(
        Guid customerAccountId,
        string exceptToken,
        string reason,
        CancellationToken ct = default
    )
    {
        var hashedToken = HashToken(exceptToken);
        var tokens = await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new RefreshTokenNonRevokedByCustomerAccountSpec(customerAccountId))
            .Where(rt => rt.Token != hashedToken)
            .ToListAsync(ct);

        foreach (var token in tokens)
        {
            token.Revoke(reason);
        }
    }

    private static string HashToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return token;
        if (
            token.Length == 64
            && token.All(c =>
                (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')
            )
        )
        {
            return token.ToLowerInvariant();
        }
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static IDisposable BeginPreAuth(string operation) =>
        RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            $"RefreshTokenRepository.{operation}"
        );
}
