using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Update role command
/// </summary>
public sealed record UpdateRoleCommand(
    string Id,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    int Priority
) : ICommand, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Update;
    public string AuditEntityType => "Role";
    public string? AuditEntityId => Id;
}

/// <summary>
/// Delete role command
/// </summary>
/// <param name="Id">Encrypted role ID to delete</param>
/// <param name="FallbackRoleId">Optional encrypted role ID to transfer admins to before deletion</param>
public sealed record DeleteRoleCommand(string Id, string? FallbackRoleId = null)
    : ICommand,
        IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Delete;
    public string AuditEntityType => "Role";
    public string? AuditEntityId => Id;
}

/// <summary>
/// Remove permission from role command
/// </summary>
public sealed record RemovePermissionFromRoleCommand(string RoleId, string PermissionId)
    : ICommand,
        IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.PermissionRevoked;
    public string AuditEntityType => "Role";
    public string? AuditEntityId => RoleId;
}
