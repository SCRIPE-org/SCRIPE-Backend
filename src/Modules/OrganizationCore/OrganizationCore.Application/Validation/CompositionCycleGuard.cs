namespace OrganizationCore.Application.Validation;

/// <summary>
/// Pure cycle-detection for the two same-module self-referencing hierarchies in this module
/// (BusinessUnit.ParentBusinessUnitId, Department.ParentDepartmentId): given the ancestor chain
/// of the proposed parent (already walked by the repository), would assigning it make
/// <paramref name="entityId"/> its own ancestor? Kept dependency-free so it is trivially unit
/// testable without a database. Shared across both entities since the check is identical --
/// self-reference or a transitive cycle through the proposed parent's existing ancestor chain.
/// </summary>
public static class CompositionCycleGuard
{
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
