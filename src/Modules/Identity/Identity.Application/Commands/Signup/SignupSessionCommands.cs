using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Signup;

// ── Query ────────────────────────────────────────────────────────────────────

/// <summary>
/// Get the current status of a signup session by its Ref.
/// Returns "unknown" for refs that don't match any session (not an error — expired rows are hard-deleted).
/// </summary>
public sealed record GetSignupStatusQuery(string Ref) : IQuery<SignupStatusResult>;

// ── Commands ─────────────────────────────────────────────────────────────────

/// <summary>
/// Atomically consume a completed SignupSession and issue JWT credentials.
/// Single-use enforcement: only one successful call per Ref is possible (G16).
/// </summary>
public sealed record ConsumeSignupSessionCommand(
    string SignupRef,
    string? DeviceInfo,
    string? IpAddress
) : ICommand<SignupCompleteResult>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Abandon a pending/awaiting-payment signup session.
/// Soft-deletes the newly created tenant and marks the session as Abandoned.
/// Also expiries the associated Stripe Checkout Session (best-effort).
/// </summary>
public sealed record AbandonSignupSessionCommand(string SignupRef) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Validate and return the plan snapshot for a pending/awaiting-payment session.
/// Returns null for unknown refs, terminal states, or hard-deleted sessions.
/// Rate-limited on the same "signup-status" policy as GET /status.
/// </summary>
public sealed record ResumeSignupSessionQuery(string SignupRef) : IQuery<ResumeSessionResult?>;

/// <summary>
/// Prepare a plan-change operation on the Identity side:
///   1. Verifies the session is in a changeable state (Pending or AwaitingPayment).
///   2. Resets the session back to Pending, clearing the old checkout session ID + subscription ID.
///   3. Returns the old IDs so the Host can cancel them in Entitlements.
/// The signupRef itself does NOT change — the finalize page continues polling the same ref.
/// </summary>
public sealed record PrepareChangePlanCommand(string SignupRef)
    : ICommand<PrepareChangePlanResult>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Host-dispatched after Entitlements creates the Stripe Checkout Session:
/// records the checkout session ID on the SignupSession (the correlation key the
/// activation webhook matches), snapshots the chosen plan, and transitions
/// Pending → AwaitingPayment. The signupRef itself never goes to Stripe.
/// </summary>
public sealed record AttachCheckoutToSignupSessionCommand(
    string SignupRef,
    /// <summary>Stripe checkout session ID (cs_xxx).</summary>
    string CheckoutSessionId,
    /// <summary>Encrypted Entitlements subscription ID (stored opaquely, no FK).</summary>
    string SubscriptionId,
    /// <summary>"monthly" | "yearly".</summary>
    string? BillingCycle,
    /// <summary>"USD" | "EUR" | "SAR".</summary>
    string? Currency
) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
