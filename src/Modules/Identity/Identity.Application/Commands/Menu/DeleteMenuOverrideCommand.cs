using Core.Application.Caching;
using Core.Application.Messaging;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to delete a menu override by its ID.
/// Invalidates the MenuItems cache so the tree re-fetches fresh data.
/// </summary>
public sealed record DeleteMenuOverrideCommand(Guid Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:"];
}
