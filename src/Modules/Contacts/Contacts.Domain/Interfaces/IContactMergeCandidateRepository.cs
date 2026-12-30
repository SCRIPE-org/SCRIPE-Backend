using Core.Domain.Abstractions;
using Contacts.Domain.Entities;

namespace Contacts.Domain.Interfaces;

/// <summary>
/// ContactMergeCandidate repository interface
/// </summary>
public interface IMergeCandidateRepository : IRepository<ContactMergeCandidate, Guid>
{
    /// <summary>
    /// Get paginated list of contactMergeCandidates with optional search
    /// </summary>
    Task<(IReadOnlyList<ContactMergeCandidate> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<ContactMergeCandidate> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? contactId,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, ct);
}
