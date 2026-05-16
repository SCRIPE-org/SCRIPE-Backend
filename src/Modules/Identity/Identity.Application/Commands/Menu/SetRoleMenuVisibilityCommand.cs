using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to set role-level menu item visibility — invalidates menu cache.
/// </summary>
public sealed record SetRoleMenuVisibilityCommand(Guid RoleId, Guid MenuItemId, bool IsVisible)
    : IRequest<Result>,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "MyMenu:"];
}
