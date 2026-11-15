namespace Identity.Application.Commands.Auth;

/// <summary>
/// Result returned when a magic-link login request is accepted.
/// </summary>
public sealed record MagicLinkRequestResult(bool Sent);
