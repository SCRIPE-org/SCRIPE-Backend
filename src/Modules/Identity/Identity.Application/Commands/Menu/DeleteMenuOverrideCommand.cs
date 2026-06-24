using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for delete menu override command.
/// Contains fields such as Id, RequiredFeatureName.
/// </summary>
public sealed record DeleteMenuOverrideCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:"];
    public string RequiredFeatureName => "Identity.MenuCustomization.Enabled";
}
