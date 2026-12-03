namespace Core.Application.Validation;

/// <summary>
/// Pure cycle-detection for same-module self-referencing entity hierarchies: given the ancestor chain
/// of a proposed parent (walked by the repository), determines whether assigning
/// <paramref name="proposedParentId"/> as parent of <paramref name="entityId"/> would create a cycle.
/// Kept dependency-free so every module with hierarchical composition can share it cleanly.
/// </summary>
public static class CompositionCycleGuard
{
    /// <summary>
    /// Determines whether assigning <paramref name="proposedParentId"/> as the parent of
    /// <paramref name="entityId"/> would introduce a direct or transitive cycle.
    /// </summary>
    public static bool WouldCreateCycle(
        Guid entityId,
        Guid proposedParentId,
        IReadOnlyList<Guid> proposedParentAncestorIds
    )
    {
        if (proposedParentId == entityId)
        {
            return true;
        }

        return proposedParentAncestorIds.Contains(entityId);
    }
}
