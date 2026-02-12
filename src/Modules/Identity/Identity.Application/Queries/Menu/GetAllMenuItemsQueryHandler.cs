using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Handler for GetAllMenuItemsQuery.
/// Returns all non-deleted menu items as a tree (including inactive).
/// Used by the admin menu management page.
/// </summary>
public sealed class GetAllMenuItemsQueryHandler
    : IQueryHandler<GetAllMenuItemsQuery, IReadOnlyList<MenuItemResponse>>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetAllMenuItemsQueryHandler(
        IMenuItemRepository menuItemRepository,
        IIdEncryptionService idEncryption
    )
    {
        _menuItemRepository = menuItemRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<MenuItemResponse>>> Handle(
        GetAllMenuItemsQuery request,
        CancellationToken ct
    )
    {
        var allItems = await _menuItemRepository.GetAllIncludingInactiveAsync(ct);

        var tree = BuildTree(allItems, null);

        return tree;
    }

    private List<MenuItemResponse> BuildTree(
        IReadOnlyList<Identity.Domain.Entities.MenuItem> items,
        Guid? parentId
    )
    {
        return items
            .Where(m => m.ParentMenuItemId == parentId)
            .OrderBy(m => m.Order)
            .Select(m => new MenuItemResponse(
                _idEncryption.Encrypt(m.Id),
                m.Slug,
                m.NameEn,
                m.NameAr,
                m.Href,
                m.Icon,
                m.Order,
                m.Resource,
                null, // No per-user actions in admin view
                BuildTree(items, m.Id),
                m.IsActive
            ))
            .ToList();
    }
}
