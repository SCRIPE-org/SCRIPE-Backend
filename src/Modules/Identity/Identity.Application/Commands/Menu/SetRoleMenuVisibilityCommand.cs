using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for set role menu visibility command.
/// Contains fields such as RoleId.
/// </summary>
public sealed record SetRoleMenuVisibilityCommand(Guid RoleId, Guid MenuItemId, bool IsVisible)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "AuthorizedNavigation:"];
}
