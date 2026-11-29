using Core.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Services;

/// <summary>
/// Answers existence checks for the 7 PartyKernel entity types registered in
/// <see cref="Core.Application.CoreEntityTypeCatalog"/>. Tenant scoping is handled by
/// each repository's underlying DbContext (automatic EF query filter on the entity's
/// own <c>TenantId</c> column, same as every other read in this module) -- the
/// explicit <c>tenantId</c> parameter is accepted for interface consistency but the
/// ambient filter already does the real enforcement.
/// </summary>
public sealed class PartyKernelEntityExistenceChecker(
    IPartyRepository parties,
    IPartyPersonRepository partyPeople,
    IPartyOrganizationRepository partyOrganizations,
    IPartyRoleRepository partyRoles,
    IPartyRelationshipRepository partyRelationships,
    IContactPointRepository contactPoints,
    IMergeCandidateRepository mergeCandidates
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "party.party",
        "party.person",
        "party.organization",
        "party.role",
        "party.relationship",
        "party.contact-point",
        "party.merge-candidate",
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
            "party.party" => await parties.GetByIdAsync(entityId, ct) is not null,
            "party.person" => await partyPeople.GetByIdAsync(entityId, ct) is not null,
            "party.organization" => await partyOrganizations.GetByIdAsync(entityId, ct) is not null,
            "party.role" => await partyRoles.GetByIdAsync(entityId, ct) is not null,
            "party.relationship" => await partyRelationships.GetByIdAsync(entityId, ct) is not null,
            "party.contact-point" => await contactPoints.GetByIdAsync(entityId, ct) is not null,
            "party.merge-candidate" => await mergeCandidates.GetByIdAsync(entityId, ct) is not null,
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
            "party.party" => (await parties.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "party.person" => (await partyPeople.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "party.organization" => (
                await partyOrganizations.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "party.role" => (await partyRoles.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "party.relationship" => (
                await partyRelationships.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "party.contact-point" => (
                await contactPoints.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "party.merge-candidate" => (
                await mergeCandidates.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            _ => [],
        };

        return found.ToHashSet();
    }
}
