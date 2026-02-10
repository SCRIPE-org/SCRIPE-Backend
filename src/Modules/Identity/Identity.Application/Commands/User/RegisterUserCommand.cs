using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.User;

/// <summary>
/// Register user (client) command
/// </summary>
public sealed record RegisterUserCommand(
    string Username,
    string Password,
    string? Email,
    string? PhoneNumber,
    Guid? TenantId
) : ICommand<TokenResponse>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Create;
    public string AuditEntityType => "User";
}
