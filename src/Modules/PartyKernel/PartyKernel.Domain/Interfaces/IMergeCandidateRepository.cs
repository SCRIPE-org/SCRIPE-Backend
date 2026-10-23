using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

/// <summary>
/// MergeCandidate repository interface
/// </summary>
public interface IMergeCandidateRepository : IRepository<MergeCandidate, Guid>
{
    /// <summary>
    /// Get paginated list of mergeCandidates with optional search
    /// </summary>
    Task<(IReadOnlyList<MergeCandidate> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          CancellationToken ct = default);

    Task<(IReadOnlyList<MergeCandidate> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search,
          Guid? partyId,
          CancellationToken ct = default) =>
        GetPagedAsync(page, pageSize, search, ct);
}