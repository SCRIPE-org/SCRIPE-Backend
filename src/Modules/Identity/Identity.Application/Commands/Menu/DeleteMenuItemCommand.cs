using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for delete menu item command.
/// Contains fields such as Id.
/// </summary>
public sealed record DeleteMenuItemCommand(Guid Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "MyMenu:"];
}
