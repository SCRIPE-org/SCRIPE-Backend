using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.User;

/// <summary>
/// Command to update user profile
/// </summary>
public record UpdateUserCommand(
    string Id,
    string? FirstName,
    string? LastName,
    string? MiddleName,
    DateTime? BirthDate,
    int? Gender,
    string? Country,
    string? Government,
    string? City,
    string? Notes
) : ICommand, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Update;
    public string AuditEntityType => "User";
    public string? AuditEntityId => Id;
}

/// <summary>
/// Command to delete user (soft delete)
/// </summary>
public record DeleteUserCommand(string Id) : ICommand, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Delete;
    public string AuditEntityType => "User";
    public string? AuditEntityId => Id;
}

/// <summary>
/// Command to activate/deactivate user
/// </summary>
public record SetUserActiveCommand(string Id, bool IsActive) : ICommand, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Update;
    public string AuditEntityType => "User";
    public string? AuditEntityId => Id;
}

/// <summary>
/// Command to unlock a locked user account
/// </summary>
public record UnlockUserCommand(string Id) : ICommand, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.AccountUnlocked;
    public string AuditEntityType => "User";
    public string? AuditEntityId => Id;
}
