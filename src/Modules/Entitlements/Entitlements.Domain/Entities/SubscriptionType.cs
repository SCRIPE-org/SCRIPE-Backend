namespace Entitlements.Domain.Entities;

/// <summary>Type of subscription.</summary>
public enum SubscriptionType
{
    /// <summary>Primary plan subscription.</summary>
    Base = 0,

    /// <summary>Temporary trial (Phase 2).</summary>
    Trial = 1,

    /// <summary>Purchased module add-on (Phase 2).</summary>
    AddOn = 2,
}
