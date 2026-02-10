using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to soft-delete a menu item.
/// </summary>
public sealed record DeleteMenuItemCommand(Guid Id) : ICommand, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Delete;
    public string AuditEntityType => "Menu";
}
