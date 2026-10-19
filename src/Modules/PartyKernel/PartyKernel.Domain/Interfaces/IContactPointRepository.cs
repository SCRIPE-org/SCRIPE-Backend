using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

/// <summary>
/// ContactPoint repository interface
/// </summary>
public interface IContactPointRepository : IRepository<ContactPoint, Guid>
{
    /// <summary>
    /// Get a non-deleted contact point whose parent is non-deleted, without tracking it.
    /// </summary>
    Task<ContactPoint?> GetByIdReadOnlyAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get paginated list of contactPoints with optional search
    /// </summary>
    Task<(IReadOnlyList<ContactPoint> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          CancellationToken ct = default);

    Task<(IReadOnlyList<ContactPoint> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search,
          Guid? partyId,
          CancellationToken ct = default) =>
        GetPagedAsync(page, pageSize, search, ct);
}

