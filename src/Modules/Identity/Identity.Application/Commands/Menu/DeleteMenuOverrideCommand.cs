using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to delete a menu override by its ID.
/// Invalidates the MenuItems cache so the tree re-fetches fresh data.
/// </summary>
public sealed record DeleteMenuOverrideCommand(Guid Id)
    : IRequest<Result>,
        IInvalidatesCache,
        IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:"];
    public string RequiredFeatureName => "Identity.MenuCustomization.Enabled";
}
