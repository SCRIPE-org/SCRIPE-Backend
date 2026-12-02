namespace CRM.Domain.Enums;

/// <summary>
/// Status of a CRM Lead in the intake and qualification pipeline.
/// </summary>
public enum LeadStatus
{
    /// <summary>
    /// Newly ingested lead pending initial qualification.
    /// </summary>
    New = 0,

    /// <summary>
    /// Commercial representative has actively initiated qualification or engagement.
    /// </summary>
    Working = 1,

    /// <summary>
    /// Lead has been qualified as a legitimate commercial buying intent.
    /// Ready for conversion to Opportunity.
    /// </summary>
    Qualified = 2,

    /// <summary>
    /// Lead has been converted into an Opportunity (terminal state).
    /// </summary>
    Converted = 3,

    /// <summary>
    /// Lead disqualified or declined with a recorded rationale (terminal state).
    /// </summary>
    Disqualified = 4,
}
