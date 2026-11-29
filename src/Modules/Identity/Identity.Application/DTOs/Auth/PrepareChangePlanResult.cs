namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Internal-only result returned by PrepareChangePlanCommand.
/// Consumed by the Host controller to (a) cancel old Entitlements state
/// and (b) create a new checkout session with the existing tenant.
/// </summary>
/// <param name="TenantId">Encrypted Identity tenant ID — passed to AssignEditionSelfServiceCommand.</param>
/// <param name="SubscriptionId">Encrypted Entitlements subscription ID to cancel (null if session never reached AwaitingPayment).</param>
/// <param name="OldCheckoutSessionId">Stripe checkout session ID to expire (null if never created).</param>
/// <param name="CustomerEmail">Signup email address — for the new Stripe checkout customer email field.</param>
public sealed record PrepareChangePlanResult(
    string TenantId,
    string? SubscriptionId,
    string? OldCheckoutSessionId,
    string CustomerEmail
);
