namespace CRM.Domain.Enums;

/// <summary>
/// Lifecycle status of a persistent CRM workflow approval decision record.
/// </summary>
public enum CrmApprovalDecisionStatus
{
    /// <summary>
    /// Approval requested and awaiting decision.
    /// </summary>
    Pending = 0,

    /// <summary>
    /// Transition or commercial gate approved.
    /// </summary>
    Approved = 1,

    /// <summary>
    /// Transition or commercial gate rejected.
    /// </summary>
    Rejected = 2,
}
