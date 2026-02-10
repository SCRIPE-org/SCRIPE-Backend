using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Update admin command
/// </summary>
public sealed record UpdateAdminCommand(
    string Id,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Notes,
    bool? IsActive
) : ICommand, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Update;
    public string AuditEntityType => "Admin";
    public string? AuditEntityId => Id;
}

/// <summary>
/// Delete admin command (soft delete)
/// </summary>
public sealed record DeleteAdminCommand(string Id) : ICommand, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Delete;
    public string AuditEntityType => "Admin";
    public string? AuditEntityId => Id;
}

/// <summary>
/// Activate/deactivate admin command
/// </summary>
public sealed record SetAdminActiveCommand(string Id, bool IsActive) : ICommand, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.AdminStatusChanged;
    public string AuditEntityType => "Admin";
    public string? AuditEntityId => Id;
}

/// <summary>
/// Change admin password command
/// </summary>
public sealed record ChangeAdminPasswordCommand(
    string AdminId,
    string CurrentPassword,
    string NewPassword
) : ICommand, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.PasswordChanged;
    public string AuditEntityType => "Admin";
    public string? AuditEntityId => AdminId;
}

/// <summary>
/// Reset admin password (by super admin)
/// </summary>
public sealed record ResetAdminPasswordCommand(string AdminId, string NewPassword)
    : ICommand,
        IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.PasswordReset;
    public string AuditEntityType => "Admin";
    public string? AuditEntityId => AdminId;
}
