using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Prepare a plan-change operation on the Identity side:
/// 1. Verifies the session is in a changeable state (Pending or AwaitingPayment).
/// 2. Resets the session back to Pending, clearing the old checkout session ID + subscription ID.
/// 3. Returns the old IDs so the Host can cancel them in Entitlements.
/// The signupRef itself does NOT change — the finalize page continues polling the same ref.
/// </summary>
public sealed record PrepareChangePlanCommand(string SignupRef)
    : ICommand<PrepareChangePlanResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IPreAuthRlsRequest
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a signup session plan changes.</summary>
    public string[] CachePrefixesToInvalidate => ["SignupSessions:"];
}
