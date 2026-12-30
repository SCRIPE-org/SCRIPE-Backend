using System.Linq.Expressions;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;
using Contacts.Domain.Specifications;
using Contacts.Infrastructure.Persistence;
using Core.Domain.Abstractions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Persistence.Repositories;

/// <summary>
/// PersonProfile repository implementation
/// </summary>
public class PersonProfileRepository : Repository<PersonProfile, Guid>, IPersonProfileRepository
{
    public PersonProfileRepository(ContactsDbContext context)
        : base(context) { }

    public Task<PersonProfile?> GetByContactIdAsync(
        Guid contactId,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .Where(HasActiveContact())
            .FirstOrDefaultAsync(person => person.ContactId == contactId && !person.IsDeleted, ct);

    public Task<PersonProfile?> GetByContactIdForUpdateAsync(
        Guid contactId,
        CancellationToken ct = default
    ) =>
        DbSet
            .Where(HasActiveContact())
            .FirstOrDefaultAsync(person => person.ContactId == contactId && !person.IsDeleted, ct);

    public override async Task<PersonProfile?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(person => !person.IsDeleted && !person.ContactNavigation.IsDeleted)
            .FirstOrDefaultAsync(person => person.Id.Equals(id), ct);

    public override async Task<PersonProfile?> GetByIdAsync(
        Guid id,
        string[] includes,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(person => !person.IsDeleted && !person.ContactNavigation.IsDeleted);
        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.FirstOrDefaultAsync(person => person.Id.Equals(id), ct);
    }

    public override async Task<IReadOnlyList<PersonProfile>> GetAllAsync(
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(person => !person.IsDeleted && !person.ContactNavigation.IsDeleted)
            .ToListAsync(ct);

    public override async Task<IReadOnlyList<PersonProfile>> GetAllAsync(
        string[] includes,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(person => !person.IsDeleted && !person.ContactNavigation.IsDeleted);
        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.ToListAsync(ct);
    }

    public override async Task<IReadOnlyList<PersonProfile>> FindAsync(
        Expression<Func<PersonProfile, bool>> predicate,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(person => !person.IsDeleted && !person.ContactNavigation.IsDeleted)
            .Where(predicate)
            .ToListAsync(ct);

    public override async Task<bool> ExistsAsync(
        Expression<Func<PersonProfile, bool>> predicate,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(person => !person.IsDeleted && !person.ContactNavigation.IsDeleted)
            .AnyAsync(predicate, ct);

    public override async Task<int> CountAsync(
        Expression<Func<PersonProfile, bool>>? predicate = null,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(person => !person.IsDeleted && !person.ContactNavigation.IsDeleted);
        return predicate is null
            ? await query.CountAsync(ct)
            : await query.Where(predicate).CountAsync(ct);
    }

    public override async Task<IReadOnlyList<PersonProfile>> FindAsync(
        ISpecification<PersonProfile> specification,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(person => !person.IsDeleted && !person.ContactNavigation.IsDeleted)
            .Where(specification.ToExpression())
            .ToListAsync(ct);

    public override async Task<bool> ExistsAsync(
        ISpecification<PersonProfile> specification,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(person => !person.IsDeleted && !person.ContactNavigation.IsDeleted)
            .AnyAsync(specification.ToExpression(), ct);

    public override async Task<int> CountAsync(
        ISpecification<PersonProfile> specification,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(person => !person.IsDeleted && !person.ContactNavigation.IsDeleted)
            .Where(specification.ToExpression())
            .CountAsync(ct);

    public override IQueryable<PersonProfile> AsQueryable() =>
        DbSet.Where(person => !person.IsDeleted && !person.ContactNavigation.IsDeleted);

    public override IQueryable<PersonProfile> AsNoTracking() => AsQueryable().AsNoTracking();

    public Task<(IReadOnlyList<PersonProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, null, ct);

    public async Task<(IReadOnlyList<PersonProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? contactId,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking()
            .Where(HasActiveContact())
            .Where(new NotDeletedSpec<PersonProfile>());

        if (contactId.HasValue && contactId.Value != Guid.Empty)
        {
            query = query.Where(e => e.ContactId == contactId.Value);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new PersonProfileSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    private static Expression<Func<PersonProfile, bool>> HasActiveContact() =>
        person => person.ContactNavigation != null && !person.ContactNavigation.IsDeleted;

    public async Task<bool> ContactIdExistsAsync(
        Guid contactId,
        Guid tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AnyAsync(
                e =>
                    e.TenantId == tenantId
                    && e.ContactId == contactId
                    && (!excludeId.HasValue || e.Id != excludeId.Value),
                ct
            );
    }
}
