using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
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
        return await AsNoTracking().FirstOrDefaultAsync(rt => rt.Token == token, ct);
    }

    public async Task RevokeAllForUserAsync(
        Guid userId,
        string? reason = null,
        CancellationToken ct = default
    )
    {
        var tokens = await AsQueryable()
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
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
            .Where(rt => rt.AdminId == adminId && rt.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var token in tokens)
        {
            token.Revoke(reason ?? "Admin logout");
        }
    }

    public async Task CleanupExpiredAsync(CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-30);
        var expired = await AsQueryable().Where(rt => rt.ExpiresAt < cutoff).ToListAsync(ct);

        DeleteRange(expired);
    }

    public async Task<List<RefreshToken>> GetActiveByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(rt =>
                rt.AdminId == adminId && rt.RevokedAt == null && rt.ExpiresAt > DateTime.UtcNow
            )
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
            .Where(rt => rt.AdminId == adminId && rt.RevokedAt == null && rt.Token != exceptToken)
            .ToListAsync(ct);

        foreach (var token in tokens)
        {
            token.Revoke(reason);
        }
    }
}
