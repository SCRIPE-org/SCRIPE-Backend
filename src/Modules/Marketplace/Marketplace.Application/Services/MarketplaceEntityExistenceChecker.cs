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
/// </summary>
public sealed class MarketplaceEntityExistenceChecker(
    IDeveloperProfileRepository developerProfiles
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } = ["marketplace.developer-profile"];

    public async Task<bool> ExistsAsync(string entityTypeKey, Guid entityId, Guid? tenantId, CancellationToken ct)
    {
        return entityTypeKey switch
        {
            "marketplace.developer-profile" => await developerProfiles.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }
}
