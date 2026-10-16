using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Domain.Specifications;
using PartyKernel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

/// <summary>
/// MergeCandidate repository implementation
/// </summary>
public class MergeCandidateRepository : Repository<MergeCandidate, Guid>, IMergeCandidateRepository
{
    public MergeCandidateRepository(PartyKernelDbContext context)
    : base(context) { }

    public Task<(IReadOnlyList<MergeCandidate> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          CancellationToken ct = default) =>
        GetPagedAsync(page, pageSize, search, null, ct);

    public async Task<(IReadOnlyList<MergeCandidate> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search,
          Guid? partyId,
          CancellationToken ct = default)
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<MergeCandidate>());

        if (partyId.HasValue && partyId.Value != Guid.Empty)
        {
            query = query.Where(m => m.PrimaryPartyId == partyId.Value || m.DuplicatePartyId == partyId.Value);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new MergeCandidateSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
        .OrderByDescending(e => e.CreatedAt)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToListAsync(ct);

        return (items, totalCount);
    }
}