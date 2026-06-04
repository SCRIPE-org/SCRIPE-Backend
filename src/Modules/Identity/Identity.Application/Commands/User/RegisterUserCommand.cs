using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.User;

/// <summary>
/// Register user (client) command
/// </summary>
public sealed record RegisterUserCommand(
    string Username,
    string Password,
    string? Email,
    string? PhoneNumber,
    string TenantCode
) : ICommand<TokenResponse>, IWebhookEmitter
{
    public string WebhookEventType => "user.created";
}
