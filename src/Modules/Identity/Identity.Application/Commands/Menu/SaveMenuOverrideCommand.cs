using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Domain.Entities;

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
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["MenuItems:"];
    public string RequiredFeatureName => "Identity.MenuCustomization.Enabled";
}
