using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;

namespace Compliance.Application.Services;

/// <summary>
/// Tenant scoping is handled by each repository's underlying DbContext (automatic EF query
/// filter on the entity's own TenantId column, same as every other read in this module) --
/// the explicit tenantId parameter is accepted for interface consistency but the ambient
/// filter already does the real enforcement. This also correctly resolves existence for a
/// no-tenant/platform caller: both DataSubjectRequest and RetentionPolicy have a nullable
/// TenantId where null means a genuine platform-level/global record (see each entity's own
/// doc comment), and the ambient filter's "TenantId is null OR TenantId == CurrentTenantId"
/// disjunct (BaseDbContext.ApplyTenantFilters) already surfaces those global rows to every
/// tenant, and exclusively those rows to a caller with no tenant context -- same pattern as
/// PartyKernelEntityExistenceChecker.
/// </summary>
public sealed class ComplianceEntityExistenceChecker(
    IDataSubjectRequestRepository dataSubjectRequests,
    IRetentionPolicyRepository retentionPolicies,
    IDataInventoryRepository dataInventoryItems
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    ["compliance.dsr", "compliance.retention-policy", "compliance.data-inventory"];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "compliance.dsr" => await dataSubjectRequests.GetByIdAsync(entityId, ct) is not null,
            "compliance.retention-policy" => await retentionPolicies.GetByIdAsync(entityId, ct)
                is not null,
            "compliance.data-inventory" => await dataInventoryItems.GetByIdAsync(entityId, ct)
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
            "compliance.dsr" => (
                await dataSubjectRequests.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "compliance.retention-policy" => (
                await retentionPolicies.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "compliance.data-inventory" => (
                await dataInventoryItems.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            _ => [],
        };

        return found.ToHashSet();
    }
}
