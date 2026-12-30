using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;
using Contacts.Domain.Specifications;
using Contacts.Infrastructure.Persistence;

namespace Contacts.Infrastructure.Persistence.Repositories;

/// <summary>
/// ContactMergeCandidate repository implementation
/// </summary>
public class MergeCandidateRepository : Repository<ContactMergeCandidate, Guid>, IMergeCandidateRepository
{
    public MergeCandidateRepository(ContactsDbContext context)
        : base(context) { }

    public Task<(IReadOnlyList<ContactMergeCandidate> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, null, ct);

    public async Task<(IReadOnlyList<ContactMergeCandidate> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? contactId,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<ContactMergeCandidate>());

        if (contactId.HasValue && contactId.Value != Guid.Empty)
        {
            query = query.Where(m =>
                m.PrimaryContactId == contactId.Value || m.DuplicateContactId == contactId.Value
            );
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
