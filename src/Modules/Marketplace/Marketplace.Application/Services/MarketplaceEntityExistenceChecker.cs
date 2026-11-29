using Core.Application.Abstractions;
using Marketplace.Domain.Interfaces;

namespace Marketplace.Application.Services;

/// <summary>
/// Tenant scoping is handled by the repository's underlying DbContext (automatic EF query
/// filter on DeveloperProfile.TenantId, same as every other read in this module) -- the
/// explicit tenantId parameter is accepted for interface consistency but the ambient filter
/// already does the real enforcement. DeveloperProfile.TenantId is non-nullable (simple case,
/// no system-level/tenant-global rows to reason about). Same pattern as
/// PartyKernelEntityExistenceChecker.
///
/// "marketplace.applisting" resolves AppListing by its own id directly, not by joining
/// through DeveloperProfile -- AppListing has no TenantId column of its own (it is owned
/// indirectly via DeveloperProfileId -> DeveloperProfile.TenantId). This mirrors the
/// deliberate decision recorded on the entity-type registration: custom-field values
/// against an app listing get stamped with whoever is writing, not the listing's tenant.
/// AppListing entity reference resolution should account for indirect developer tenancy
/// when configuring cross-module entity reference pickers.
///
/// "marketplace.app-review" resolves AppReview the same direct-by-id way; AppReview does
/// carry its own non-null TenantId so the ambient EF query filter enforces tenant scoping
/// same as DeveloperProfile.
/// </summary>
public sealed class MarketplaceEntityExistenceChecker(
    IDeveloperProfileRepository developerProfiles,
    IAppListingRepository appListings,
    IAppReviewRepository appReviews
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    ["marketplace.developer-profile", "marketplace.applisting", "marketplace.app-review"];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "marketplace.developer-profile" => await developerProfiles.GetByIdAsync(entityId, ct)
                is not null,
            "marketplace.applisting" => await appListings.GetByIdAsync(entityId, ct) is not null,
            "marketplace.app-review" => await appReviews.GetByIdAsync(entityId, ct) is not null,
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
            "marketplace.developer-profile" => (
                await developerProfiles.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "marketplace.applisting" => (
                await appListings.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "marketplace.app-review" => (
                await appReviews.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            _ => [],
        };

        return found.ToHashSet();
    }
}
