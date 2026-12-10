namespace CRM.Domain.Enums;

/// <summary>
/// Target CRM entity types eligible for individual record manager grants.
/// </summary>
public enum CrmGrantEntityType
{
    /// <summary>Commercial Lead entity target.</summary>
    Lead = 1,

    /// <summary>Commercial Account entity target.</summary>
    Account = 2,

    /// <summary>Commercial Contact entity target.</summary>
    Contact = 3,

    /// <summary>Commercial Opportunity entity target.</summary>
    Opportunity = 4,

    /// <summary>Commercial Sales Activity entity target.</summary>
    Activity = 5,
}
