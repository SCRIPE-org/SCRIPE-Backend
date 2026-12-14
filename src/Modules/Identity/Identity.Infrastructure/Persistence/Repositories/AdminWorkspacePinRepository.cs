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

    /// <summary>
    /// Initializes a new instance of <see cref="AdminWorkspacePinRepository"/>.
    /// </summary>
    public AdminWorkspacePinRepository(IdentityDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AdminWorkspacePin>> GetByAdminIdAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await _context
            .AdminWorkspacePins.AsNoTracking()
            .Where(p => p.AdminId == adminId && p.TenantId == tenantId && !p.IsDeleted)
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.PinnedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<AdminWorkspacePin?> GetAsync(
        Guid adminId,
        Guid? tenantId,
        Guid workspaceId,
        CancellationToken ct = default
    )
    {
        return await _context.AdminWorkspacePins.FirstOrDefaultAsync(
            p =>
                p.AdminId == adminId
                && p.TenantId == tenantId
                && p.WorkspaceId == workspaceId
                && !p.IsDeleted,
            ct
        );
    }

    /// <inheritdoc />
    public async Task<AdminWorkspacePin?> GetIncludingDeletedAsync(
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

    /// <inheritdoc />
    public async Task<bool> HasAnyPinsAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await _context
            .AdminWorkspacePins.AsNoTracking()
            .AnyAsync(p => p.AdminId == adminId && p.TenantId == tenantId, ct);
    }

    /// <inheritdoc />
    public async Task<AdminWorkspacePinSnapshot> GetSnapshotForAdminAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var allPins = await _context
            .AdminWorkspacePins.AsNoTracking()
            .Where(p => p.AdminId == adminId && p.TenantId == tenantId)
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.PinnedAt)
            .ToListAsync(ct);

        var activePins = allPins.Where(p => !p.IsDeleted).ToArray();
        return new AdminWorkspacePinSnapshot(activePins, allPins.Count > 0);
    }

    /// <inheritdoc />
    public async Task AddAsync(AdminWorkspacePin pin, CancellationToken ct = default)
    {
        await _context.AdminWorkspacePins.AddAsync(pin, ct);
    }

    /// <inheritdoc />
    public void Remove(AdminWorkspacePin pin)
    {
        _context.AdminWorkspacePins.Remove(pin);
    }

    /// <inheritdoc />
    public async Task<int> GetNextSortOrderAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var maxOrder = await _context
            .AdminWorkspacePins.AsNoTracking()
            .Where(p => p.AdminId == adminId && p.TenantId == tenantId && !p.IsDeleted)
            .Select(p => (int?)p.SortOrder)
            .MaxAsync(ct);

        return (maxOrder ?? -10) + 10;
    }
}
