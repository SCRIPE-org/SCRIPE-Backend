using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Handler for GetAllMenuItemsQuery.
/// Returns all non-deleted menu items as a tree (including inactive).
/// Used by the admin menu management page.
/// Now embeds per-item override info (User + Tenant scope) so the
/// frontend does not need a separate /navigation/overrides call.
/// </summary>
public sealed class GetAllMenuItemsQueryHandler
    : IRequestHandler<GetAllMenuItemsQuery, Result<IReadOnlyList<MenuItemResponse>>>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAllMenuItemsQueryHandler"/>.
    /// </summary>
    /// <param name="menuItemRepository">Repository for retrieving menu item definitions.</param>
    /// <param name="overrideRepository">Repository for resolving tenant and user menu overrides.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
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

    /// <summary>
    /// Handles <see cref="GetAllMenuItemsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<IReadOnlyList<MenuItemResponse>>> Handle(
        GetAllMenuItemsQuery request,
        CancellationToken ct
    )
    {
        var allItems = await _menuItemRepository.GetAllIncludingInactiveAsync(ct);

        // ── Pre-build a stable Guid → encrypted-ID map ──────────────────
        // Because IdEncryptionService uses random IV, calling Encrypt(sameGuid)
        // twice produces DIFFERENT strings. We must encrypt each GUID exactly
        // once and reuse the same string for both node IDs and override
        // parentMenuItemIdOverride so the frontend can match them.
        var idMap = new Dictionary<Guid, string>();
        foreach (var item in allItems)
        {
            if (!idMap.ContainsKey(item.Id))
                idMap[item.Id] = _idEncryption.Encrypt(item.Id);
        }

        // Fetch overrides for this admin (User + Tenant scope)
        var adminTenantId = _currentUser.ContextTenantId ?? _currentUser.ClaimTenantId;
        var overrides = await _overrideRepository.GetResolvedOverridesAsync(
            _currentUser.Id,
            adminTenantId,
            ct
        );

        // Also add override IDs to the map
        foreach (var ov in overrides)
        {
            if (!idMap.ContainsKey(ov.Id))
                idMap[ov.Id] = _idEncryption.Encrypt(ov.Id);
        }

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

        var tree = BuildTree(allItems, null, userOverrides, tenantOverrides, idMap);

        return tree;
    }

    private List<MenuItemResponse> BuildTree(
        IReadOnlyList<Identity.Domain.Entities.MenuItem> items,
        Guid? parentId,
        Dictionary<Guid, TenantMenuOverride> userOverrides,
        Dictionary<Guid, TenantMenuOverride> tenantOverrides,
        Dictionary<Guid, string> idMap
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
                        idMap[uov.Id],
                        uov.NameEnOverride,
                        uov.NameArOverride,
                        uov.OrderOverride,
                        LookupParentOverride(uov.ParentMenuItemIdOverride, idMap),
                        uov.IsHidden
                    );
                }

                if (tenantOverrides.TryGetValue(m.Id, out var tov))
                {
                    tenantOv = new MenuItemOverrideInfo(
                        idMap[tov.Id],
                        tov.NameEnOverride,
                        tov.NameArOverride,
                        tov.OrderOverride,
                        LookupParentOverride(tov.ParentMenuItemIdOverride, idMap),
                        tov.IsHidden
                    );
                }

                return new MenuItemResponse(
                    idMap[m.Id],
                    m.Slug,
                    m.NameEn,
                    m.NameAr,
                    m.Href,
                    m.Icon,
                    m.Order,
                    m.Resource,
                    null, // No per-user actions in admin view
                    BuildTree(items, m.Id, userOverrides, tenantOverrides, idMap),
                    m.IsActive,
                    m.RequiresTenantContext,
                    userOv,
                    tenantOv,
                    WorkspaceId: m.WorkspaceId.HasValue
                        ? _idEncryption.Encrypt(m.WorkspaceId.Value)
                        : null,
                    IsSystem: m.IsSystem
                );
            })
            .ToList();
    }

    /// <summary>
    /// Looks up the parent override GUID in the pre-built idMap.
    /// This ensures the encrypted string matches the target node's ID exactly.
    /// null = no override, Guid.Empty = root, valid Guid = use idMap lookup.
    /// </summary>
    private static string? LookupParentOverride(
        Guid? parentOverride,
        Dictionary<Guid, string> idMap
    )
    {
        if (parentOverride == null)
            return null;
        if (parentOverride == Guid.Empty)
            return ""; // Root sentinel
        // Use the pre-built map so the encrypted string matches the node's ID
        if (idMap.TryGetValue(parentOverride.Value, out var encrypted))
            return encrypted;
        // Fallback: should not happen, but just in case
        return null;
    }
}
