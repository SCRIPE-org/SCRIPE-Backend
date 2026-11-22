using Core.Application.Abstractions;

namespace Hrms.Application.Commands;

/// <summary>
/// Validates <c>StaffAssignment.OrganizationUnitId</c> -- a raw encrypted-id string with
/// no accompanying type key. The frontend field is a single free-text "Organization Unit"
/// input (never a type-aware picker: see <c>staff-assignment.en.ts</c>'s
/// "Enter the organization unit's ID" placeholder), and OrganizationCore owns 6 plausible
/// entity types (Branch/BusinessUnit/Department/LegalEntity/Site/Team, per
/// <c>CoreEntityTypeCatalog</c>) with nothing in the product distinguishing which one a
/// given assignment means. So an id is accepted if it exists as ANY OrganizationCore-owned
/// type, checked dynamically against whatever <see cref="IEntityTypeRegistry"/> currently
/// reports OrganizationCore owns (not a hardcoded list of 6 -- stays correct if
/// OrganizationCore registers a 7th type later).
/// </summary>
internal static class OrganizationUnitValidator
{
    private const string OrganizationCoreModule = "OrganizationCore";

    public static async Task<bool> ExistsAsync(
        Guid entityId,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry entityExistence,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var organizationCoreKeys = entityTypes
            .GetAll()
            .Where(t =>
                t.OwningModule.Equals(OrganizationCoreModule, StringComparison.OrdinalIgnoreCase)
            )
            .Select(t => t.Key);

        foreach (var key in organizationCoreKeys)
        {
            if (await entityExistence.ExistsAsync(key, entityId, tenantId, ct))
                return true;
        }

        return false;
    }
}
