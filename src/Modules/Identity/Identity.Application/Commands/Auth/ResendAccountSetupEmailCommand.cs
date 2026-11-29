using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Resend account setup email to a tenant admin.
/// Generates a new token and invalidates the old one.
/// </summary>
/// <param name="AdminId">Encrypted admin ID.</param>
public sealed record ResendAccountSetupEmailCommand(string AdminId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a setup email is resent.</summary>
    public string[] CachePrefixesToInvalidate => ["Admin:", "Auth:"];
}
