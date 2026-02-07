using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class RolePermissionRepository : IRolePermissionRepository
{
    private readonly IdentityDbContext _context;

    public RolePermissionRepository(IdentityDbContext context)
    {
        _context = context;
    }

    public async Task<List<RolePermission>> GetByRoleIdAsync(Guid roleId, CancellationToken ct = default)
    {
        return await _context.RolePermissions
            .IgnoreQueryFilters() // Get ALL (Active + Deleted) to manage state correctly
            .Where(rp => rp.RoleId == roleId)
            .ToListAsync(ct);
    }

    public async Task<RolePermission?> GetAsync(Guid roleId, Guid permissionId, CancellationToken ct = default)
    {
        return await _context.RolePermissions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(rp => rp.RoleId == roleId && rp.PermissionId == permissionId, ct);
    }

    public async Task AddAsync(RolePermission rolePermission, CancellationToken ct = default)
    {
        await _context.RolePermissions.AddAsync(rolePermission, ct);
    }

    public async Task DeleteAsync(RolePermission rolePermission, CancellationToken ct = default)
    {
        // Entity<T> handles Soft Delete automatically when State = Deleted
        _context.RolePermissions.Remove(rolePermission);
        await Task.CompletedTask;
    }
}
