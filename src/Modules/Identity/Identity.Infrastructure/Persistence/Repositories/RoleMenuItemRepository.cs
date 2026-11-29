using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Role Menu Item Repository component within the identity, billing, or system layers.
/// </summary>
public class RoleMenuItemRepository : IRoleMenuItemRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="RoleMenuItemRepository"/>.
    /// </summary>
    public RoleMenuItemRepository(IdentityDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RoleMenuItem>> GetByRoleIdsAsync(
        IEnumerable<Guid> roleIds,
        CancellationToken ct = default
    )
    {
        var roleIdList = roleIds.ToList();
        return await _context
            .RoleMenuItems.AsNoTracking()
            .Where(rm => roleIdList.Contains(rm.RoleId))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task SetVisibilityAsync(
        Guid roleId,
        Guid menuItemId,
        bool isVisible,
        CancellationToken ct = default
    )
    {
        var existing = await _context.RoleMenuItems.FirstOrDefaultAsync(
            rm => rm.RoleId == roleId && rm.MenuItemId == menuItemId,
            ct
        );

        if (existing != null)
        {
            existing.IsVisible = isVisible;
        }
        else
        {
            _context.RoleMenuItems.Add(
                new RoleMenuItem
                {
                    RoleId = roleId,
                    MenuItemId = menuItemId,
                    IsVisible = isVisible,
                }
            );
        }

        await _context.SaveChangesAsync(ct);
    }

    /// <inheritdoc />
    public async Task RemoveAsync(Guid roleId, Guid menuItemId, CancellationToken ct = default)
    {
        var existing = await _context.RoleMenuItems.FirstOrDefaultAsync(
            rm => rm.RoleId == roleId && rm.MenuItemId == menuItemId,
            ct
        );

        if (existing != null)
        {
            _context.RoleMenuItems.Remove(existing);
            await _context.SaveChangesAsync(ct);
        }
    }

    /// <inheritdoc />
    public async Task BulkSetVisibilityAsync(
        Guid roleId,
        IEnumerable<(Guid MenuItemId, bool IsVisible)> items,
        CancellationToken ct = default
    )
    {
        var itemList = items.ToList();
        var menuItemIds = itemList.Select(i => i.MenuItemId).ToList();

        var existingItems = await _context
            .RoleMenuItems.Where(rm => rm.RoleId == roleId && menuItemIds.Contains(rm.MenuItemId))
            .ToListAsync(ct);

        var existingDict = existingItems.ToDictionary(rm => rm.MenuItemId);

        foreach (var (menuItemId, isVisible) in itemList)
        {
            if (existingDict.TryGetValue(menuItemId, out var existing))
            {
                existing.IsVisible = isVisible;
            }
            else
            {
                _context.RoleMenuItems.Add(
                    new RoleMenuItem
                    {
                        RoleId = roleId,
                        MenuItemId = menuItemId,
                        IsVisible = isVisible,
                    }
                );
            }
        }

        await _context.SaveChangesAsync(ct);
    }
}
