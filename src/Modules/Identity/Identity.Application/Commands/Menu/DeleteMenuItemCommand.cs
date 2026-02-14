using Core.Application.Caching;
using Core.Application.Messaging;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to soft-delete a menu item — invalidates menu cache
/// </summary>
public sealed record DeleteMenuItemCommand(Guid Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "MyMenu:"];
}
