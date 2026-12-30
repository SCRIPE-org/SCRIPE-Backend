using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;

namespace Contacts.Application.Services;

/// <summary>
/// Answers existence checks for the 7 Contacts entity types registered in
/// <see cref="Core.Application.CoreEntityTypeCatalog"/>. Tenant scoping is handled by
/// each repository's underlying DbContext (automatic EF query filter on the entity's
/// own <c>TenantId</c> column, same as every other read in this module) -- the
/// explicit <c>tenantId</c> parameter is accepted for interface consistency but the
/// ambient filter already does the real enforcement.
/// </summary>
public sealed class ContactsEntityExistenceChecker(
    IContactRepository contacts,
    IPersonProfileRepository personProfiles,
    IOrganizationProfileRepository organizationProfiles,
    IContactRoleRepository contactRoles,
    IContactRelationshipRepository contactRelationships,
    IContactPointRepository contactPoints,
    IMergeCandidateRepository contactMergeCandidates
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "contacts.contact",
        "contacts.person",
        "contacts.organization",
        "contacts.role",
        "contacts.relationship",
        "contacts.contact-point",
        "contacts.merge-candidate",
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
            "contacts.contact" => await contacts.GetByIdAsync(entityId, ct) is not null,
            "contacts.person" => await personProfiles.GetByIdAsync(entityId, ct) is not null,
            "contacts.organization" => await organizationProfiles.GetByIdAsync(entityId, ct)
                is not null,
            "contacts.role" => await contactRoles.GetByIdAsync(entityId, ct) is not null,
            "contacts.relationship" => await contactRelationships.GetByIdAsync(entityId, ct)
                is not null,
            "contacts.contact-point" => await contactPoints.GetByIdAsync(entityId, ct) is not null,
            "contacts.merge-candidate" => await contactMergeCandidates.GetByIdAsync(entityId, ct)
                is not null,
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
            "contacts.contact" => (await contacts.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "contacts.person" => (await personProfiles.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "contacts.organization" => (
                await organizationProfiles.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "contacts.role" => (await contactRoles.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "contacts.relationship" => (
                await contactRelationships.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "contacts.contact-point" => (
                await contactPoints.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "contacts.merge-candidate" => (
                await contactMergeCandidates.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            _ => [],
        };

        return found.ToHashSet();
    }
}
