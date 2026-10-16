using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

/// <summary>
/// PartyPerson repository interface
/// </summary>
public interface IPartyPersonRepository : IRepository<PartyPerson, Guid>
{
    Task<PartyPerson?> GetByPartyIdAsync(Guid partyId, CancellationToken ct = default);
    /// <summary>Returns the active profile tracked for a canonical identity update.</summary>
    Task<PartyPerson?> GetByPartyIdForUpdateAsync(Guid partyId, CancellationToken ct = default);
    /// <summary>
    /// Get paginated list of partyPeople with optional search
    /// </summary>
    Task<(IReadOnlyList<PartyPerson> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          CancellationToken ct = default);

    Task<(IReadOnlyList<PartyPerson> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search,
          Guid? partyId,
          CancellationToken ct = default) =>
        GetPagedAsync(page, pageSize, search, ct);

    /// <summary>
    /// Whether a PartyPerson row exists for this tenant and PartyId, optionally excluding one
    /// row for Update. Includes soft-deleted rows because the database's unique PartyId index
    /// also reserves them until purge.
    /// </summary>
    Task<bool> PartyIdExistsAsync(
        Guid partyId,
        Guid tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default);
}
