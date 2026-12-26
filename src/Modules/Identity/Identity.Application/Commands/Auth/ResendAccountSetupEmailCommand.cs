using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Resend account setup email to a tenant user.
/// Generates a new token and invalidates the old one.
/// </summary>
/// <param name="UserId">Encrypted user ID.</param>
public sealed record ResendAccountSetupEmailCommand(string UserId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a setup email is resent.</summary>
    public string[] CachePrefixesToInvalidate => ["Admin:", "Auth:"];
}
