using Contacts.Domain.Entities;
using Core.Domain.Abstractions;

namespace Contacts.Domain.Interfaces;

/// <summary>
/// OrganizationProfile repository interface
/// </summary>
public interface IOrganizationProfileRepository : IRepository<OrganizationProfile, Guid>
{
    Task<OrganizationProfile?> GetByContactIdAsync(Guid contactId, CancellationToken ct = default);
    Task<OrganizationProfile?> GetByContactIdForUpdateAsync(
        Guid contactId,
        CancellationToken ct = default
    ) => GetByContactIdAsync(contactId, ct);

    /// <summary>
    /// Get paginated list of organizationProfiles with optional search
    /// </summary>
    Task<(IReadOnlyList<OrganizationProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<OrganizationProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? contactId,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, ct);

    /// <summary>Find coherent, active Organization profiles for shared entity pickers.</summary>
    Task<(IReadOnlyList<OrganizationProfile> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    /// <summary>Resolve one active, coherent Organization profile for a shared entity picker.</summary>
    Task<OrganizationProfile?> GetLookupByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Whether a OrganizationProfile row exists for this tenant and ContactId, optionally excluding
    /// one row for Update. Includes soft-deleted rows because the database's unique ContactId
    /// index also reserves them until purge.
    /// </summary>
    Task<bool> ContactIdExistsAsync(
        Guid contactId,
        Guid tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    );
}
