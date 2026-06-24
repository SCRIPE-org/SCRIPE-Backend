using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Identity.Domain.Entities;
using Core.Application.Common;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for save menu override command.
/// Contains fields such as MenuItemId, NameEnOverride, NameArOverride, OrderOverride.
/// </summary>
public sealed record SaveMenuOverrideCommand(
    Guid MenuItemId,
    MenuOverrideScope Scope,
    string? NameEnOverride,
    string? NameArOverride,
    int? OrderOverride,
    Guid? ParentMenuItemIdOverride,
    bool IsHidden
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:"];
    public string RequiredFeatureName => "Identity.MenuCustomization.Enabled";
}
