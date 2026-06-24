using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Otp Code Repository component within the identity, billing, or system layers.
/// </summary>
public class OtpCodeRepository : Repository<OtpCode, Guid>, IOtpCodeRepository
{
    public OtpCodeRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<OtpCode?> GetValidCodeAsync(
        Guid? userId,
        Guid? adminId,
        string code,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(o => o.UserId == userId || o.AdminId == adminId)
            .Where(o => o.Code == code && !o.IsUsed && o.ExpiresAt > DateTime.UtcNow)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<OtpCode?> GetLatestValidAsync(
        string email,
        int purpose,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(new OtpValidByEmailSpec(email, purpose))
            .OrderByDescending(o => o.ExpiresAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<int> CountRecentAsync(
        string email,
        int purpose,
        DateTime since,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(o => o.Email == email && o.Purpose == purpose)
            .Where(o => o.ExpiresAt > since)
            .CountAsync(ct);
    }

    public async Task InvalidateAllAsync(string email, int purpose, CancellationToken ct = default)
    {
        var codes = await AsQueryable()
            .Where(new OtpUnusedByEmailSpec(email, purpose))
            .ToListAsync(ct);

        foreach (var code in codes)
        {
            code.Invalidate();
        }
    }

    public async Task InvalidateAllForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var codes = await AsQueryable()
            .Where(new OtpUnusedByUserSpec(userId))
            .ToListAsync(ct);

        foreach (var code in codes)
        {
            code.Invalidate();
        }
    }

    public async Task InvalidateAllForAdminAsync(Guid adminId, CancellationToken ct = default)
    {
        var codes = await AsQueryable()
            .Where(new OtpUnusedByAdminSpec(adminId))
            .ToListAsync(ct);

        foreach (var code in codes)
        {
            code.Invalidate();
        }
    }

    public async Task CleanupExpiredAsync(CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-7);
        var expired = await AsQueryable()
            .Where(new OtpExpiredBeforeSpec(cutoff))
            .ToListAsync(ct);

        DeleteRange(expired);
    }
}
