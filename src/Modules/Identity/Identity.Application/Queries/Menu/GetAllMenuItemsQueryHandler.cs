using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Handler for GetAllMenuItemsQuery.
/// Returns all non-deleted menu items as a tree (including inactive).
/// Used by the admin menu management page.
/// Now embeds per-item override info (User + Tenant scope) so the
/// frontend does not need a separate /overrides/my call.
/// </summary>
public sealed class GetAllMenuItemsQueryHandler
    : IQueryHandler<GetAllMenuItemsQuery, IReadOnlyList<MenuItemResponse>>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetAllMenuItemsQueryHandler(
        IMenuItemRepository menuItemRepository,
        ITenantMenuOverrideRepository overrideRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _menuItemRepository = menuItemRepository;
        _overrideRepository = overrideRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<MenuItemResponse>>> Handle(
        GetAllMenuItemsQuery request,
        CancellationToken ct
    )
    {
        var allItems = await _menuItemRepository.GetAllIncludingInactiveAsync(ct);

        // Fetch overrides for this admin (User + Tenant scope)
        var overrides = await _overrideRepository.GetResolvedOverridesAsync(
            _currentUser.Id,
            _currentUser.TenantId,
            ct
        );

        // Split into per-scope dictionaries keyed by MenuItemId
        var userOverrides = new Dictionary<Guid, TenantMenuOverride>();
        var tenantOverrides = new Dictionary<Guid, TenantMenuOverride>();

        foreach (var ov in overrides)
        {
            if (ov.Scope == MenuOverrideScope.User)
                userOverrides[ov.MenuItemId] = ov;
            else if (ov.Scope == MenuOverrideScope.Tenant)
                tenantOverrides[ov.MenuItemId] = ov;
        }

        var tree = BuildTree(allItems, null, userOverrides, tenantOverrides);

        return tree;
    }

    private List<MenuItemResponse> BuildTree(
        IReadOnlyList<Identity.Domain.Entities.MenuItem> items,
        Guid? parentId,
        Dictionary<Guid, TenantMenuOverride> userOverrides,
        Dictionary<Guid, TenantMenuOverride> tenantOverrides
    )
    {
        return items
            .Where(m => m.ParentMenuItemId == parentId)
            .OrderBy(m => m.Order)
            .Select(m =>
            {
                // Look up overrides for this menu item
                MenuItemOverrideInfo? userOv = null;
                MenuItemOverrideInfo? tenantOv = null;

                if (userOverrides.TryGetValue(m.Id, out var uov))
                {
                    userOv = new MenuItemOverrideInfo(
                        _idEncryption.Encrypt(uov.Id),
                        uov.NameEnOverride,
                        uov.NameArOverride,
                        uov.OrderOverride,
                        EncryptParentOverride(uov.ParentMenuItemIdOverride),
                        uov.IsHidden
                    );
                }

                if (tenantOverrides.TryGetValue(m.Id, out var tov))
                {
                    tenantOv = new MenuItemOverrideInfo(
                        _idEncryption.Encrypt(tov.Id),
                        tov.NameEnOverride,
                        tov.NameArOverride,
                        tov.OrderOverride,
                        EncryptParentOverride(tov.ParentMenuItemIdOverride),
                        tov.IsHidden
                    );
                }

                return new MenuItemResponse(
                    _idEncryption.Encrypt(m.Id),
                    m.Slug,
                    m.NameEn,
                    m.NameAr,
                    m.Href,
                    m.Icon,
                    m.Order,
                    m.Resource,
                    null, // No per-user actions in admin view
                    BuildTree(items, m.Id, userOverrides, tenantOverrides),
                    m.IsActive,
                    userOv,
                    tenantOv
                );
            })
            .ToList();
    }

    /// <summary>
    /// Encrypts a parent menu item ID override for the response.
    /// Handles the Guid.Empty sentinel (meaning "move to root") by returning empty string.
    /// null = no override, Guid.Empty = root, valid Guid = encrypted ID.
    /// </summary>
    private string? EncryptParentOverride(Guid? parentOverride)
    {
        if (parentOverride == null)
            return null;
        if (parentOverride == Guid.Empty)
            return ""; // Root sentinel
        return _idEncryption.Encrypt(parentOverride.Value);
    }
}
