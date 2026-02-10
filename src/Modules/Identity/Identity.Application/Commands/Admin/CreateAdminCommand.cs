using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Create admin command
/// RoleIds is required - admin must be assigned to at least one role at creation
/// </summary>
public sealed record CreateAdminCommand(
    string Username,
    string Password,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Notes,
    List<string> RoleIds, // Required - at least one role
    Guid? TenantId = null
) : ICommand<string>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Create;
    public string AuditEntityType => "Admin";
}
