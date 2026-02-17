using Core.Application.Caching;
using Core.Application.Messaging;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to set role-level menu item visibility — invalidates menu cache.
/// </summary>
public sealed record SetRoleMenuVisibilityCommand(Guid RoleId, Guid MenuItemId, bool IsVisible)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "MyMenu:"];
}
