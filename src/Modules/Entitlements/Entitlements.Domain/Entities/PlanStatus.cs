namespace Entitlements.Domain.Entities;

/// <summary>
/// Lifecycle status of a tenant plan (Tier 2).
/// Controls visibility and assignability of the plan.
///
/// State transitions:
///   Draft → Published  (OK — plan goes live)
///   Published → Archived (OK — no new signups, existing subs maintained)
///   Archived → Published/Draft (BLOCKED — prevents accidental reactivation)
///   Draft → Archived (OK — discard without publishing)
/// </summary>
public enum PlanStatus
{
    /// <summary>Being configured — invisible to end-users and self-service.</summary>
    Draft = 0,

    /// <summary>Live — visible to users (if IsPublic), assignable via admin or self-service.</summary>
    Published = 1,

    /// <summary>Retired — no new subscriptions, existing subscribers maintained.</summary>
    Archived = 2,
}
