namespace Marketplace.Domain.Enums;

/// <summary>
/// Defines utility methods and parameters for the Review Task Status component within the identity, billing, or system layers.
/// </summary>
public enum ReviewTaskStatus
{
    /// <summary>Task created but no reviewer has started work yet.</summary>
    Pending = 0,

    /// <summary>A reviewer has been assigned and is actively evaluating.</summary>
    InProgress = 1,

    /// <summary>Reviewer approved the submission — listing can be published.</summary>
    Approved = 2,

    /// <summary>Reviewer rejected the submission — developer notified with feedback.</summary>
    Rejected = 3,

    /// <summary>Task escalated to a senior reviewer for further evaluation.</summary>
    Escalated = 4,
}
