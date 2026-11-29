using Core.Application.Abstractions;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Services;

/// <summary>
/// Answers existence checks for the 6 OrganizationCore entity types registered in
/// <see cref="Core.Application.CoreEntityTypeCatalog"/>. Tenant scoping is handled by
/// each repository's underlying DbContext (automatic EF query filter on the entity's
/// own <c>TenantId</c> column, same as every other read in this module) -- the
/// explicit <c>tenantId</c> parameter is accepted for interface consistency but the
/// ambient filter already does the real enforcement.
/// </summary>
public sealed class OrganizationCoreEntityExistenceChecker(
    ILegalEntityRepository legalEntities,
    IBusinessUnitRepository businessUnits,
    IBranchRepository branches,
    ISiteRepository sites,
    IDepartmentRepository departments,
    ITeamRepository teams
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "organization.legal-entity",
        "organization.business-unit",
        "organization.branch",
        "organization.site",
        "organization.department",
        "organization.team",
    ];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "organization.legal-entity" => await legalEntities.GetByIdAsync(entityId, ct)
                is not null,
            "organization.business-unit" => await businessUnits.GetByIdAsync(entityId, ct)
                is not null,
            "organization.branch" => await branches.GetByIdAsync(entityId, ct) is not null,
            "organization.site" => await sites.GetByIdAsync(entityId, ct) is not null,
            "organization.department" => await departments.GetByIdAsync(entityId, ct) is not null,
            "organization.team" => await teams.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        IReadOnlyList<Guid> found = entityTypeKey switch
        {
            "organization.legal-entity" => (
                await legalEntities.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "organization.business-unit" => (
                await businessUnits.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "organization.branch" => (await branches.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "organization.site" => (await sites.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "organization.department" => (
                await departments.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "organization.team" => (await teams.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            _ => [],
        };

        return found.ToHashSet();
    }
}
