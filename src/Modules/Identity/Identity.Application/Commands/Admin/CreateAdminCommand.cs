using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Create admin command
/// </summary>
public sealed record CreateAdminCommand(
    string Username,
    string Password,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Notes,
    Guid? TenantId = null
) : ICommand<string>;
