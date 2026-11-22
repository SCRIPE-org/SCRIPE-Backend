namespace Marketplace.Domain.Enums;

/// <summary>
/// Defines utility methods and parameters for the Submission Status component within the identity, billing, or system layers.
/// </summary>
public enum SubmissionStatus
{
    /// <summary>Initial state — developer has submitted but review has not started.</summary>
    Submitted = 0,

    /// <summary>Automated security and compatibility scan is in progress.</summary>
    InAutomatedScan = 1,

    /// <summary>Human reviewer is evaluating the submission.</summary>
    InManualReview = 2,

    /// <summary>Submission passed all checks and the listing can be published.</summary>
    Approved = 3,

    /// <summary>Submission failed review — developer must fix issues and resubmit.</summary>
    Rejected = 4,

    /// <summary>Reviewer requested specific changes before re-evaluation.</summary>
    RevisionsRequested = 5,
}
