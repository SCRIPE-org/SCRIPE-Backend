using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;
using Contacts.Domain.Specifications;
using Contacts.Infrastructure.Persistence;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Persistence.Repositories;

/// <summary>
/// ContactRole repository implementation
/// </summary>
public class ContactRoleRepository : Repository<ContactRole, Guid>, IContactRoleRepository
{
    /// <summary>
    /// Creates a repository for tenant-scoped Contact role persistence.
    /// </summary>
    /// <param name="context">The scoped Contacts persistence context.</param>
    public ContactRoleRepository(ContactsDbContext context)
        : base(context) { }

    /// <summary>
    /// Finds a role only while both the role and its owning Contact remain visible.
    /// </summary>
    /// <param name="id">The role identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The visible role, or null when it is absent or its Contact is deleted.</returns>
    public override Task<ContactRole?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        DbSet
            .Where(role => !role.IsDeleted && !role.ContactNavigation.IsDeleted)
            .FirstOrDefaultAsync(role => role.Id == id, ct);

    public Task<(IReadOnlyList<ContactRole> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, null, ct);

    public async Task<(IReadOnlyList<ContactRole> Items, int TotalCount)> GetPagedAsync(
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
            .Where(new NotDeletedSpec<ContactRole>())
            .Where(role => !role.ContactNavigation.IsDeleted);

        if (contactId.HasValue && contactId.Value != Guid.Empty)
        {
            query = query.Where(e => e.ContactId == contactId.Value);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new ContactRoleSearchSpec(search));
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
