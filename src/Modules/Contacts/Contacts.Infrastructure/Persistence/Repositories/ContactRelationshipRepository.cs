using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;
using Contacts.Domain.Specifications;
using Contacts.Infrastructure.Persistence;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Persistence.Repositories;

/// <summary>
/// ContactRelationship repository implementation
/// </summary>
public class ContactRelationshipRepository
    : Repository<ContactRelationship, Guid>,
        IContactRelationshipRepository
{
    /// <summary>
    /// Creates a repository for tenant-scoped Contact relationship persistence.
    /// </summary>
    /// <param name="context">The scoped Contacts persistence context.</param>
    public ContactRelationshipRepository(ContactsDbContext context)
        : base(context) { }

    /// <summary>
    /// Finds a relationship only while the relationship and both endpoint Contacts remain visible.
    /// </summary>
    /// <param name="id">The relationship identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The visible relationship, or null when absent or either Contact is deleted.</returns>
    public override Task<ContactRelationship?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        DbSet
            .Where(relationship =>
                !relationship.IsDeleted
                && !relationship.SourceContactNavigation.IsDeleted
                && !relationship.TargetContactNavigation.IsDeleted
            )
            .FirstOrDefaultAsync(relationship => relationship.Id == id, ct);

    public Task<(IReadOnlyList<ContactRelationship> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedAsync(tenantId, page, pageSize, search, null, ct);

    public async Task<(IReadOnlyList<ContactRelationship> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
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

        var query = AsNoTracking()
            .Where(new NotDeletedSpec<ContactRelationship>())
            .Where(relationship => relationship.TenantId == tenantId)
            .Where(relationship =>
                !relationship.SourceContactNavigation.IsDeleted
                && !relationship.TargetContactNavigation.IsDeleted
            );

        if (contactId.HasValue && contactId.Value != Guid.Empty)
        {
            query = query.Where(r =>
                r.SourceContactId == contactId.Value || r.TargetContactId == contactId.Value
            );
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new ContactRelationshipSearchSpec(search));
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
