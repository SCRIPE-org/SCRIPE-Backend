using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class OtpCodeRepository : Repository<OtpCode, Guid>, IOtpCodeRepository
{
    public OtpCodeRepository(IdentityDbContext context) : base(context) { }

    public async Task<OtpCode?> GetValidCodeAsync(Guid? userId, Guid? adminId, string code, CancellationToken ct = default)
    {
        return await AsQueryable()
            .Where(o => o.UserId == userId || o.AdminId == adminId)
            .Where(o => o.Code == code && !o.IsUsed && o.ExpiresAt > DateTime.UtcNow)
            .FirstOrDefaultAsync(ct);
    }

    public async Task InvalidateAllForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var codes = await AsQueryable()
            .Where(o => o.UserId == userId && !o.IsUsed)
            .ToListAsync(ct);

        foreach (var code in codes)
        {
            code.Invalidate();
        }
    }

    public async Task InvalidateAllForAdminAsync(Guid adminId, CancellationToken ct = default)
    {
        var codes = await AsQueryable()
            .Where(o => o.AdminId == adminId && !o.IsUsed)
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
            .Where(o => o.ExpiresAt < cutoff)
            .ToListAsync(ct);

        DeleteRange(expired);
    }
}
