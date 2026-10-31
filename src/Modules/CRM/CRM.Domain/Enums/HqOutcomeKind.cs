namespace CRM.Domain.Enums;

/// <summary>
/// HQ-only commercial outcome kind (SCRIPE HQ tenant only).
/// </summary>
public enum HqOutcomeKind
{
    NewSaaS = 0,
    ExistingTenantExpansion = 1,
    DeliveryEngagement = 2,
    PartnerEngagement = 3,
    OtherCommercialOutcome = 4
}
