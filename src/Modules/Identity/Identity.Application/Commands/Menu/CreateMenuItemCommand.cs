using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for create menu item command.
/// Contains fields such as Slug, NameEn, NameAr, Href.
/// </summary>
public sealed record CreateMenuItemCommand(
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
    Guid? WorkspaceId = null,
    bool RequiresTenantContext = false
) : ICommand<Guid>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "MyMenu:"];
}
