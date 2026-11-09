using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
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
    string TenantCode
) : ICommand<TokenResponse>, IWebhookEmitter, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string WebhookEventType => "user.created";
}
