using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

/// <summary>
/// PartyRole repository interface
/// </summary>
public interface IPartyRoleRepository : IRepository<PartyRole, Guid>
{
    /// <summary>
    /// Get paginated list of partyRoles with optional search
    /// </summary>
    Task<(IReadOnlyList<PartyRole> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          CancellationToken ct = default);

    Task<(IReadOnlyList<PartyRole> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search,
          Guid? partyId,
          CancellationToken ct = default) =>
        GetPagedAsync(page, pageSize, search, ct);
}