namespace Entitlements.Domain.Entities;

/// <summary>
/// The strategy for rolling out an edition version to tenants.
/// </summary>
public enum RolloutStrategy
{
    /// <summary>Apply to all tenants immediately.</summary>
    Immediate = 0,

    /// <summary>Apply when each tenant's subscription renews.</summary>
    AtRenewal = 1,

    /// <summary>Apply at the scheduled date/time.</summary>
    Scheduled = 2,

    /// <summary>Canary rollout — deploy to a percentage of tenants first, then expand.</summary>
    Staged = 3,
}

/// <summary>
/// The current status of an edition version rollout.
/// </summary>
public enum RolloutStatus
{
    /// <summary>Being edited — not yet published.</summary>
    Draft = 0,

    /// <summary>Published but waiting for scheduled time or renewal cycles.</summary>
    Pending = 1,

    /// <summary>Staged rollout in progress — partially deployed.</summary>
    Rolling = 2,

    /// <summary>Fully deployed to all tenants.</summary>
    Completed = 3,

    /// <summary>Admin canceled before completion.</summary>
    Canceled = 4,
}
