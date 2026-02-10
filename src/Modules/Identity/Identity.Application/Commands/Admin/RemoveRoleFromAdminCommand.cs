using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Remove role from admin command
/// </summary>
public sealed record RemoveRoleFromAdminCommand(string AdminId, string RoleId, string? TenantId)
    : ICommand<bool>,
        IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.RoleUnassigned;
    public string AuditEntityType => "Admin";
    public string? AuditEntityId => AdminId;
}
