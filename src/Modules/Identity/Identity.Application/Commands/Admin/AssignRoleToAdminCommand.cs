using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Assign role to admin command
/// </summary>
public sealed record AssignRoleToAdminCommand(
    string AdminId, // Encrypted
    string RoleId, // Encrypted
    string? TenantId, // Encrypted, null = global
    bool InheritToChildren = false,
    DateTime? ExpiresAt = null
) : ICommand<bool>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.RoleAssigned;
    public string AuditEntityType => "Admin";
    public string? AuditEntityId => AdminId;
}
