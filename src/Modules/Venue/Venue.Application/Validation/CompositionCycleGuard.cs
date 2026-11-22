namespace Venue.Application.Validation;

/// <summary>
/// Pure cycle-detection for the same-module composition self-reference: given the ancestor
/// chain of the proposed parent (already walked by the repository), would assigning it make
/// <paramref name="resourceId"/> its own ancestor? Kept dependency-free so it is trivially unit
/// testable without a database.
/// </summary>
public static class CompositionCycleGuard
{
    /// <summary>
    /// Determines whether assigning <paramref name="proposedParentId"/> as the parent of
    /// <paramref name="resourceId"/> would introduce a cycle.
    /// </summary>
    public static bool WouldCreateCycle(
        Guid resourceId,
        Guid proposedParentId,
        IReadOnlyList<Guid> proposedParentAncestorIds
    )
    {
        if (proposedParentId == resourceId)
        {
            return true;
        }

        return proposedParentAncestorIds.Contains(resourceId);
    }
}
