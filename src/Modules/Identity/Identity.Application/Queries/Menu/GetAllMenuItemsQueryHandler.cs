using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Handler for GetAllMenuItemsQuery.
/// Returns all non-deleted menu items as a tree (including inactive).
/// Used by the admin menu management page.
/// </summary>
public sealed class GetAllMenuItemsQueryHandler
    : IRequestHandler<GetAllMenuItemsQuery, Result<IReadOnlyList<MenuItemResponse>>>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAllMenuItemsQueryHandler"/>.
    /// </summary>
    /// <param name="menuItemRepository">Repository for retrieving menu item definitions.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    public GetAllMenuItemsQueryHandler(
        IMenuItemRepository menuItemRepository,
        IIdEncryptionService idEncryption
    )
    {
        _menuItemRepository = menuItemRepository;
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

        var idMap = new Dictionary<Guid, string>();
        foreach (var item in allItems)
        {
            if (!idMap.ContainsKey(item.Id))
                idMap[item.Id] = _idEncryption.Encrypt(item.Id);
        }

        var tree = BuildTree(allItems, null, idMap);

        return tree;
    }

    private List<MenuItemResponse> BuildTree(
        IReadOnlyList<Identity.Domain.Entities.MenuItem> items,
        Guid? parentId,
        Dictionary<Guid, string> idMap
    )
    {
        return items
            .Where(m => m.ParentMenuItemId == parentId)
            .OrderBy(m => m.Order)
            .Select(m =>
                new MenuItemResponse(
                    idMap[m.Id],
                    m.Slug,
                    m.NameEn,
                    m.NameAr,
                    m.Href,
                    m.Icon,
                    m.Order,
                    m.Resource,
                    null, // No per-user actions in admin view
                    BuildTree(items, m.Id, idMap),
                    m.IsActive,
                    m.RequiresTenantContext,
                    null,
                    null,
                    WorkspaceId: m.WorkspaceId.HasValue
                        ? _idEncryption.Encrypt(m.WorkspaceId.Value)
                        : null,
                    IsSystem: m.IsSystem
                )
            )
            .ToList();
    }
}
