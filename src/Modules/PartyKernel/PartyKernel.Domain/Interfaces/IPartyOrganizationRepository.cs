using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

/// <summary>
/// PartyOrganization repository interface
/// </summary>
public interface IPartyOrganizationRepository : IRepository<PartyOrganization, Guid>
{
    Task<PartyOrganization?> GetByPartyIdAsync(Guid partyId, CancellationToken ct = default);
    /// <summary>
    /// Get paginated list of partyOrganizations with optional search
    /// </summary>
    Task<(IReadOnlyList<PartyOrganization> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          CancellationToken ct = default);

    /// <summary>
    /// Whether a PartyOrganization already exists for this PartyId, optionally excluding one
    /// row (for Update). Matches the DB's own unfiltered unique index on PartyId exactly
    /// (PartyOrganizationConfiguration.cs) -- deliberately not scoped to non-deleted rows only,
    /// see the implementation for why.
    /// </summary>
    Task<bool> PartyIdExistsAsync(Guid partyId, Guid? excludeId = null, CancellationToken ct = default);
}
