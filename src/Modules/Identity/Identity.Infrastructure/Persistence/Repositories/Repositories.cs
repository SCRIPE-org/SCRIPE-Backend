using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class AdminRepository : Repository<Admin, Guid>, IAdminRepository
{
    public AdminRepository(IdentityDbContext context) : base(context) { }

    public async Task<Admin?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(a => a.Username == username, ct);
    }

    public async Task<Admin?> GetByEmailAsync(string email, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(a => a.Email == email, ct);
    }

    public async Task<bool> UsernameExistsAsync(string username, Guid? excludeId = null, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .AnyAsync(a => a.Username == username && (!excludeId.HasValue || a.Id != excludeId.Value), ct);
    }

    public async Task<Admin?> GetWithRolesAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryable()
            .Include(a => a.AdminRoles)
                .ThenInclude(ar => ar.Role)
                    .ThenInclude(r => r.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(a => a.Id == id, ct);
    }
}

public class UserRepository : Repository<User, Guid>, IUserRepository
{
    public UserRepository(IdentityDbContext context) : base(context) { }

    public async Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == username, ct);
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == email, ct);
    }

    public async Task<User?> GetByPhoneAsync(string phone, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(u => u.PhoneNumber == phone, ct);
    }

    public async Task<bool> UsernameExistsAsync(string username, Guid? excludeId = null, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .AnyAsync(u => u.Username == username && (!excludeId.HasValue || u.Id != excludeId.Value), ct);
    }

    public async Task<bool> EmailExistsAsync(string email, Guid? excludeId = null, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .AnyAsync(u => u.Email == email && (!excludeId.HasValue || u.Id != excludeId.Value), ct);
    }
}

public class RoleRepository : Repository<Role, Guid>, IRoleRepository
{
    public RoleRepository(IdentityDbContext context) : base(context) { }

    public async Task<Role?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(r => r.Code == code, ct);
    }

    public async Task<Role?> GetWithPermissionsAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryable()
            .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    public async Task<IReadOnlyList<Role>> GetBySiteAsync(Guid? siteId, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(r => r.SiteId == siteId)
            .ToListAsync(ct);
    }

    public async Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .AnyAsync(r => r.Code == code && (!excludeId.HasValue || r.Id != excludeId.Value), ct);
    }
}

public class PermissionRepository : Repository<Permission, Guid>, IPermissionRepository
{
    public PermissionRepository(IdentityDbContext context) : base(context) { }

    public async Task<Permission?> GetByCodeAsync(string resource, string action, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(p => p.Resource == resource && p.Action == action, ct);
    }

    public async Task<IReadOnlyList<Permission>> GetByCategoryAsync(string category, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(p => p.Category == category)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Permission>> GetByRoleIdAsync(Guid roleId, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(p => p.RolePermissions.Any(rp => rp.RoleId == roleId))
            .ToListAsync(ct);
    }
}

public class SiteRepository : Repository<Site, Guid>, ISiteRepository
{
    public SiteRepository(IdentityDbContext context) : base(context) { }

    public async Task<Site?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(s => s.Code == code, ct);
    }

    public async Task<IReadOnlyList<Site>> GetChildrenAsync(Guid parentId, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(s => s.ParentSiteId == parentId)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Site>> GetDescendantsAsync(Guid siteId, CancellationToken ct = default)
    {
        var site = await GetByIdAsync(siteId, ct);
        if (site == null) return [];

        return await AsNoTracking()
            .Where(s => s.HierarchyPath.Contains($"/{siteId}/") && s.Id != siteId)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Site>> GetAncestorsAsync(Guid siteId, CancellationToken ct = default)
    {
        var site = await GetByIdAsync(siteId, ct);
        if (site == null) return [];

        var ancestorIds = site.HierarchyPath
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(id => Guid.TryParse(id, out _) && id != siteId.ToString())
            .Select(Guid.Parse)
            .ToList();

        return await AsNoTracking()
            .Where(s => ancestorIds.Contains(s.Id))
            .ToListAsync(ct);
    }

    public async Task<Site?> GetRootAsync(Guid siteId, CancellationToken ct = default)
    {
        var site = await GetByIdAsync(siteId, ct);
        if (site == null) return null;

        var rootId = site.HierarchyPath
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();

        if (rootId == null || !Guid.TryParse(rootId, out var parsedRootId))
            return site;

        return await GetByIdAsync(parsedRootId, ct);
    }

    public async Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .AnyAsync(s => s.Code == code && (!excludeId.HasValue || s.Id != excludeId.Value), ct);
    }
}

public class RefreshTokenRepository : Repository<RefreshToken, Guid>, IRefreshTokenRepository
{
    private readonly IdentityDbContext _context;

    public RefreshTokenRepository(IdentityDbContext context) : base(context)
    {
        _context = context;
    }

    public async Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(rt => rt.Token == token, ct);
    }

    public async Task RevokeAllForUserAsync(Guid userId, string? reason = null, CancellationToken ct = default)
    {
        var tokens = await AsQueryable()
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var token in tokens)
        {
            token.Revoke(reason ?? "User logout");
        }
    }

    public async Task RevokeAllForAdminAsync(Guid adminId, string? reason = null, CancellationToken ct = default)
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
        var expired = await AsQueryable()
            .Where(rt => rt.ExpiresAt < cutoff)
            .ToListAsync(ct);

        DeleteRange(expired);
    }
}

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
