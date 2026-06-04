using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class RefreshTokenRepository : Repository<RefreshToken, Guid>, IRefreshTokenRepository
{
    private readonly IdentityDbContext _context;

    public RefreshTokenRepository(IdentityDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(new RefreshTokenByTokenSpec(token))
            .FirstOrDefaultAsync(ct);
    }

    public async Task RevokeAllForUserAsync(
        Guid userId,
        string? reason = null,
        CancellationToken ct = default
    )
    {
        var tokens = await AsQueryable()
            .Where(new RefreshTokenNonRevokedByUserSpec(userId))
            .ToListAsync(ct);

        foreach (var token in tokens)
        {
            token.Revoke(reason ?? "User logout");
        }
    }

    public async Task RevokeAllForAdminAsync(
        Guid adminId,
        string? reason = null,
        CancellationToken ct = default
    )
    {
        var tokens = await AsQueryable()
            .Where(new RefreshTokenNonRevokedByAdminSpec(adminId))
            .ToListAsync(ct);

        foreach (var token in tokens)
        {
            token.Revoke(reason ?? "Admin logout");
        }
    }

    public async Task CleanupExpiredAsync(CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-30);
        var expired = await AsQueryable()
            .Where(new RefreshTokenExpiredBeforeSpec(cutoff))
            .ToListAsync(ct);

        DeleteRange(expired);
    }

    public async Task<List<RefreshToken>> GetActiveByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new RefreshTokenActiveByAdminSpec(adminId))
            .OrderByDescending(rt => rt.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task RevokeAllExceptAsync(
        Guid adminId,
        string exceptToken,
        string reason,
        CancellationToken ct = default
    )
    {
        var tokens = await AsQueryable()
            .Where(new RefreshTokenNonRevokedByAdminSpec(adminId))
            .Where(rt => rt.Token != exceptToken)
            .ToListAsync(ct);

        foreach (var token in tokens)
        {
            token.Revoke(reason);
        }
    }
}
