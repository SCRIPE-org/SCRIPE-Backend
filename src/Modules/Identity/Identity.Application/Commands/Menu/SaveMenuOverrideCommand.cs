using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Identity.Domain.Entities;
using Core.Application.Common;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to save (upsert) a menu override for a specific scope.
/// TenantId/AdminId are auto-populated from the current user's JWT.
/// Invalidates the MenuItems cache so the tree re-fetches fresh data.
/// </summary>
public sealed record SaveMenuOverrideCommand(
    Guid MenuItemId,
    MenuOverrideScope Scope,
    string? NameEnOverride,
    string? NameArOverride,
    int? OrderOverride,
    Guid? ParentMenuItemIdOverride,
    bool IsHidden
) : IRequest<Result<Guid>>, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:"];
    public string RequiredFeatureName => "Identity.MenuCustomization.Enabled";
}
