using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Create admin command
/// RoleId is required - admin must be assigned to a role at creation
/// </summary>
public sealed record CreateAdminCommand(
    string Username,
    string Password,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Notes,
    string RoleId, // Required - every admin must have a role
    Guid? TenantId = null
) : ICommand<string>;

