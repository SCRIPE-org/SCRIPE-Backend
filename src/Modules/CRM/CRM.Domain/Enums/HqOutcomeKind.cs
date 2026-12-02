namespace CRM.Domain.Enums;

/// <summary>
/// HQ-only commercial outcome kind (SCRIPE HQ tenant only).
/// </summary>
public enum HqOutcomeKind
{
    /// <summary>
    /// New tenant subscription onboarded to the SCRIPE platform.
    /// </summary>
    NewSaaS = 0,

    /// <summary>
    /// Tier upgrade or expansion for an existing subscribed tenant.
    /// </summary>
    ExistingTenantExpansion = 1,

    /// <summary>
    /// Custom platform engineering or bespoke delivery engagement.
    /// </summary>
    DeliveryEngagement = 2,

    /// <summary>
    /// Strategic ecosystem partner or technology integration alliance.
    /// </summary>
    PartnerEngagement = 3,

    /// <summary>
    /// Other commercial revenue outcome.
    /// </summary>
    OtherCommercialOutcome = 4,
}
