using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to update an existing menu item — invalidates menu cache
/// </summary>
public sealed record UpdateMenuItemCommand(
    Guid Id,
    string Slug,
    string NameEn,
    string NameAr,
    string? Href,
    string? Icon,
    int Order,
    Guid? ParentMenuItemId,
    string? Resource,
    string? TenantScopeJson,
    string? FeatureFlag,
    bool IsActive,
    Guid? WorkspaceId = null,
    bool RequiresTenantContext = false
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["MenuItems:", "MyMenu:"];
}
