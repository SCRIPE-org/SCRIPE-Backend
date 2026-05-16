using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to soft-delete a menu item — invalidates menu cache
/// </summary>
public sealed record DeleteMenuItemCommand(Guid Id) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "MyMenu:"];
}
