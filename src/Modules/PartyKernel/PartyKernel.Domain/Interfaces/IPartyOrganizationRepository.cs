using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

/// <summary>
/// PartyOrganization repository interface
/// </summary>
public interface IPartyOrganizationRepository : IRepository<PartyOrganization, Guid>
{
    Task<PartyOrganization?> GetByPartyIdAsync(Guid partyId, CancellationToken ct = default);
    Task<PartyOrganization?> GetByPartyIdForUpdateAsync(
        Guid partyId,
        CancellationToken ct = default
    ) => GetByPartyIdAsync(partyId, ct);

    /// <summary>
    /// Get paginated list of partyOrganizations with optional search
    /// </summary>
    Task<(IReadOnlyList<PartyOrganization> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<PartyOrganization> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? partyId,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, ct);

    /// <summary>Find coherent, active Organization profiles for shared entity pickers.</summary>
    Task<(IReadOnlyList<PartyOrganization> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    /// <summary>Resolve one active, coherent Organization profile for a shared entity picker.</summary>
    Task<PartyOrganization?> GetLookupByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Whether a PartyOrganization row exists for this tenant and PartyId, optionally excluding
    /// one row for Update. Includes soft-deleted rows because the database's unique PartyId
    /// index also reserves them until purge.
    /// </summary>
    Task<bool> PartyIdExistsAsync(
        Guid partyId,
        Guid tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    );
}
