using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for set role menu visibility command.
/// Contains fields such as RoleId.
/// </summary>
public sealed record SetRoleMenuVisibilityCommand(Guid RoleId, Guid MenuItemId, bool IsVisible)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "MyMenu:"];
}
