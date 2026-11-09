namespace CRM.Domain.Enums;

/// <summary>
/// Transition kind recorded in append-only stage history.
/// </summary>
public enum OpportunityStageTransitionKind
{
    /// <summary>Initial opportunity creation into pipeline.</summary>
    Created = 0,

    /// <summary>Normal sequential progression to adjacent forward stage (PD-2).</summary>
    AdjacentForward = 1,

    /// <summary>Administrative override skipping intermediate stages forward.</summary>
    OverrideSkipForward = 2,

    /// <summary>Administrative override moving backward to earlier stage.</summary>
    OverrideBackward = 3,

    /// <summary>Terminal outcome closing opportunity as won (PD-4).</summary>
    ClosedWon = 4,

    /// <summary>Terminal outcome closing opportunity as lost (PD-4).</summary>
    ClosedLost = 5,

    /// <summary>Reopen of terminal opportunity restoring LastActiveStageKey (PD-3).</summary>
    Reopened = 6,
}
