namespace CRM.Domain.Enums;

/// <summary>
/// Commercial deal kind for customer opportunities.
/// </summary>
public enum DealKind
{
    /// <summary>
    /// Net new customer acquisition deal.
    /// </summary>
    NewBusiness = 0,

    /// <summary>
    /// Upsell or cross-sell expansion for an existing commercial account.
    /// </summary>
    Expansion = 1,

    /// <summary>
    /// Contract renewal or recurring subscription term extension.
    /// </summary>
    Renewal = 2,

    /// <summary>
    /// Professional services, consulting, or implementation engagement.
    /// </summary>
    Services = 3,
}
