using Core.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Requests a passwordless magic-link login email.
/// Response is always generic (enumeration-safe) — never reveals account existence.
/// </summary>
public sealed record RequestMagicLinkLoginCommand(
    string Email,
    string? TenantId = null
) : ICommand<MagicLinkRequestResult>;

public sealed record MagicLinkRequestResult(bool Sent);
