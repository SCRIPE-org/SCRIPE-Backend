namespace CRM.Domain.Enums;

/// <summary>
/// Status of an Opportunity aggregate root.
/// Open = 0, Won = 1, Lost = 2 per C1 specification.
/// </summary>
public enum OpportunityStatus
{
    /// <summary>
    /// Active commercial deal in pipeline progression.
    /// </summary>
    Open = 0,

    /// <summary>
    /// Successfully won and contracted opportunity (terminal state).
    /// </summary>
    Won = 1,

    /// <summary>
    /// Closed without winning; loss reason captured (terminal state).
    /// </summary>
    Lost = 2,
}
