using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Abandon a pending/awaiting-payment signup session.
/// Soft-deletes the newly created tenant and marks the session as Abandoned.
/// Also expires the associated Stripe Checkout Session (best-effort).
/// </summary>
public sealed record AbandonSignupSessionCommand(string SignupRef)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand,
        IPreAuthRlsRequest
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a signup session is abandoned.</summary>
    public string[] CachePrefixesToInvalidate => ["SignupSessions:", "Tenant:"];
}
