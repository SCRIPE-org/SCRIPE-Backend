using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class ExternalLoginRepository : Repository<ExternalLogin, Guid>, IExternalLoginRepository
{
    private readonly IdentityDbContext _context;

    public ExternalLoginRepository(IdentityDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<ExternalLogin?> GetByProviderAsync(
        string providerName,
        string providerKey,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(e => e.Admin)
            .Include(e => e.User)
            .FirstOrDefaultAsync(
                e => e.ProviderName == providerName && e.ProviderKey == providerKey,
                ct
            );
    }

    public async Task<IReadOnlyList<ExternalLogin>> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(e => e.IdentityProvider)
            .Where(e => e.AdminId == adminId)
            .OrderByDescending(e => e.LinkedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ExternalLogin>> GetByUserIdAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(e => e.IdentityProvider)
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.LinkedAt)
            .ToListAsync(ct);
    }

    public async Task<ExternalLogin?> GetByAdminAndProviderAsync(
        Guid adminId,
        string providerName,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(e => e.AdminId == adminId && e.ProviderName == providerName, ct);
    }

    public async Task<ExternalLogin?> GetByUserAndProviderAsync(
        Guid userId,
        string providerName,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == userId && e.ProviderName == providerName, ct);
    }

    public async Task<int> CountByAdminIdAsync(Guid adminId, CancellationToken ct = default)
    {
        return await AsNoTracking().CountAsync(e => e.AdminId == adminId, ct);
    }

    public async Task<int> CountByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        return await AsNoTracking().CountAsync(e => e.UserId == userId, ct);
    }
}
