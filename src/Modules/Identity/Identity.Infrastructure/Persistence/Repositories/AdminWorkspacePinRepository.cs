using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Admin Workspace Pin Repository component within the identity, billing, or system layers.
/// </summary>
public class AdminWorkspacePinRepository : IAdminWorkspacePinRepository
{
    private readonly IdentityDbContext _context;

    public AdminWorkspacePinRepository(IdentityDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<AdminWorkspacePin>> GetByAdminIdAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await _context
            .AdminWorkspacePins.AsNoTracking()
            .Where(p => p.AdminId == adminId && p.TenantId == tenantId)
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.PinnedAt)
            .ToListAsync(ct);
    }

    public async Task<AdminWorkspacePin?> GetAsync(
        Guid adminId,
        Guid? tenantId,
        Guid workspaceId,
        CancellationToken ct = default
    )
    {
        return await _context.AdminWorkspacePins.FirstOrDefaultAsync(
            p => p.AdminId == adminId && p.TenantId == tenantId && p.WorkspaceId == workspaceId,
            ct
        );
    }

    public async Task<bool> HasAnyPinsAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await _context.AdminWorkspacePins.AnyAsync(
            p => p.AdminId == adminId && p.TenantId == tenantId,
            ct
        );
    }

    public async Task AddAsync(AdminWorkspacePin pin, CancellationToken ct = default)
    {
        await _context.AdminWorkspacePins.AddAsync(pin, ct);
    }

    public void Remove(AdminWorkspacePin pin)
    {
        _context.AdminWorkspacePins.Remove(pin);
    }

    public async Task<int> GetNextSortOrderAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var maxOrder = await _context
            .AdminWorkspacePins.AsNoTracking()
            .Where(p => p.AdminId == adminId && p.TenantId == tenantId)
            .Select(p => (int?)p.SortOrder)
            .MaxAsync(ct);

        return (maxOrder ?? -10) + 10;
    }
}
