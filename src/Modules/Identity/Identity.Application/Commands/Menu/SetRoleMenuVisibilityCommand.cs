using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to set role-level menu item visibility.
/// </summary>
public sealed record SetRoleMenuVisibilityCommand(Guid RoleId, Guid MenuItemId, bool IsVisible)
    : ICommand,
        IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Update;
    public string AuditEntityType => "Menu";
}
