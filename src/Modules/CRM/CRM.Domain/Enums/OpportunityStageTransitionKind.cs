namespace CRM.Domain.Enums;

/// <summary>
/// Transition kind recorded in append-only stage history.
/// </summary>
public enum OpportunityStageTransitionKind
{
    Created = 0,
    AdjacentForward = 1,
    OverrideSkipForward = 2,
    OverrideBackward = 3,
    ClosedWon = 4,
    ClosedLost = 5,
    Reopened = 6
}
