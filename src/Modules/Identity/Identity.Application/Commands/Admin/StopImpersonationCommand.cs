using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Stop impersonating and return to the original admin session.
/// Reads the ImpersonatorAdminId from the current refresh token to restore the original admin.
/// Client IP and DeviceInfo are auto-populated from ICurrentUser (HttpContext).
/// </summary>
public sealed record StopImpersonationCommand(string RefreshToken) : ICommand<TokenResponse>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
