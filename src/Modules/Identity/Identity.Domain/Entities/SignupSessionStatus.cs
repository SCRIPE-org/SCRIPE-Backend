namespace Identity.Domain.Entities;

/// <summary>
/// Status progression for a self-service signup session.
/// Terminal states: Active (successful), Failed, Consumed, Abandoned.
/// </summary>
public enum SignupSessionStatus
{
    /// <summary>Session created; initial tenant and admin provisioned; payment session not yet created.</summary>
    Pending = 1,

    /// <summary>Stripe Checkout Session created; waiting for payment/trial confirmation from webhook.</summary>
    AwaitingPayment = 2,

    /// <summary>
    /// Webhook confirmed checkout complete; subscription is Active/Trialing.
    /// Ref is now consumable by POST /signup/complete-session (atomic single-use).
    /// </summary>
    Active = 3,

    /// <summary>Checkout session expired; Stripe never received payment; tenant was soft-deleted by reaper.</summary>
    Failed = 4,

    /// <summary>Ref was atomically consumed — JWT issued; this session can never be consumed again.</summary>
    Consumed = 5,

    /// <summary>User explicitly chose "Start fresh"; tenant soft-deleted; Stripe session expired.</summary>
    Abandoned = 6,
}
