namespace CRM.Domain.Enums;

/// <summary>
/// Status of an Opportunity aggregate root.
/// Open = 0, Won = 1, Lost = 2 per C1 specification.
/// </summary>
public enum OpportunityStatus
{
    Open = 0,
    Won = 1,
    Lost = 2
}
