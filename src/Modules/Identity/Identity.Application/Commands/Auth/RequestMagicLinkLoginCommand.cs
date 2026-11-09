using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Requests a passwordless magic-link login email.
/// Response is always generic (enumeration-safe) — never reveals account existence.
/// </summary>
public sealed record RequestMagicLinkLoginCommand(string Email, string? TenantId = null)
    : ICommand<MagicLinkRequestResult>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Defines utility methods and parameters for the Magic Link Request Result component within the identity, billing, or system layers.
/// </summary>
public sealed record MagicLinkRequestResult(bool Sent);
