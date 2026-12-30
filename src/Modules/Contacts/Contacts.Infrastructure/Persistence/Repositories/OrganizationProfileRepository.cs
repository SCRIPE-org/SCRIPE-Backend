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
/// OrganizationProfile repository implementation
/// </summary>
public class OrganizationProfileRepository
    : Repository<OrganizationProfile, Guid>,
        IOrganizationProfileRepository
{
    public OrganizationProfileRepository(ContactsDbContext context)
        : base(context) { }

    public Task<OrganizationProfile?> GetByContactIdAsync(
        Guid contactId,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .Where(HasActiveContact())
            .FirstOrDefaultAsync(
                organization => organization.ContactId == contactId && !organization.IsDeleted,
                ct
            );

    public Task<OrganizationProfile?> GetByContactIdForUpdateAsync(
        Guid contactId,
        CancellationToken ct = default
    ) =>
        DbSet
            .Where(HasActiveContact())
            .FirstOrDefaultAsync(
                organization => organization.ContactId == contactId && !organization.IsDeleted,
                ct
            );

    public Task<OrganizationProfile?> GetLookupByIdAsync(Guid id, CancellationToken ct = default) =>
        DbSet
            .AsNoTracking()
            .Where(HasCoherentActiveContact())
            .FirstOrDefaultAsync(organization => organization.Id == id, ct);

    public override async Task<OrganizationProfile?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.ContactNavigation.IsDeleted
            )
            .FirstOrDefaultAsync(organization => organization.Id.Equals(id), ct);

    public override async Task<OrganizationProfile?> GetByIdAsync(
        Guid id,
        string[] includes,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(organization =>
            !organization.IsDeleted && !organization.ContactNavigation.IsDeleted
        );
        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.FirstOrDefaultAsync(organization => organization.Id.Equals(id), ct);
    }

    public override async Task<IReadOnlyList<OrganizationProfile>> GetAllAsync(
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.ContactNavigation.IsDeleted
            )
            .ToListAsync(ct);

    public override async Task<IReadOnlyList<OrganizationProfile>> GetAllAsync(
        string[] includes,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(organization =>
            !organization.IsDeleted && !organization.ContactNavigation.IsDeleted
        );
        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.ToListAsync(ct);
    }

    public override async Task<IReadOnlyList<OrganizationProfile>> FindAsync(
        Expression<Func<OrganizationProfile, bool>> predicate,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.ContactNavigation.IsDeleted
            )
            .Where(predicate)
            .ToListAsync(ct);

    public override async Task<bool> ExistsAsync(
        Expression<Func<OrganizationProfile, bool>> predicate,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.ContactNavigation.IsDeleted
            )
            .AnyAsync(predicate, ct);

    public override async Task<int> CountAsync(
        Expression<Func<OrganizationProfile, bool>>? predicate = null,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(organization =>
            !organization.IsDeleted && !organization.ContactNavigation.IsDeleted
        );
        return predicate is null
            ? await query.CountAsync(ct)
            : await query.Where(predicate).CountAsync(ct);
    }

    public override async Task<IReadOnlyList<OrganizationProfile>> FindAsync(
        ISpecification<OrganizationProfile> specification,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.ContactNavigation.IsDeleted
            )
            .Where(specification.ToExpression())
            .ToListAsync(ct);

    public override async Task<bool> ExistsAsync(
        ISpecification<OrganizationProfile> specification,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.ContactNavigation.IsDeleted
            )
            .AnyAsync(specification.ToExpression(), ct);

    public override async Task<int> CountAsync(
        ISpecification<OrganizationProfile> specification,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.ContactNavigation.IsDeleted
            )
            .Where(specification.ToExpression())
            .CountAsync(ct);

    public override IQueryable<OrganizationProfile> AsQueryable() =>
        DbSet.Where(organization =>
            !organization.IsDeleted && !organization.ContactNavigation.IsDeleted
        );

    public override IQueryable<OrganizationProfile> AsNoTracking() => AsQueryable().AsNoTracking();

    public Task<(IReadOnlyList<OrganizationProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, null, ct);

    public async Task<(IReadOnlyList<OrganizationProfile> Items, int TotalCount)> GetPagedAsync(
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
            .Where(new NotDeletedSpec<OrganizationProfile>());

        if (contactId.HasValue && contactId.Value != Guid.Empty)
        {
            query = query.Where(e => e.ContactId == contactId.Value);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new OrganizationProfileSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<(
        IReadOnlyList<OrganizationProfile> Items,
        int TotalCount
    )> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var query = DbSet
            .AsNoTracking()
            .Where(HasCoherentActiveContact())
            .Where(new NotDeletedSpec<OrganizationProfile>());

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(new OrganizationProfileSearchSpec(search.Trim()));
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(organization => organization.CreatedAt)
            .ThenBy(organization => organization.ContactId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, totalCount);
    }

    private static Expression<Func<OrganizationProfile, bool>> HasActiveContact() =>
        organization =>
            organization.ContactNavigation != null && !organization.ContactNavigation.IsDeleted;

    private static Expression<Func<OrganizationProfile, bool>> HasCoherentActiveContact() =>
        organization =>
            organization.ContactNavigation != null
            && !organization.ContactNavigation.IsDeleted
            && organization.IsActive
            && organization.ContactNavigation.IsActive
            && organization.ContactNavigation.Type == Contacts.Domain.Enums.ContactType.Organization
            && organization.ContactNavigation.TenantId == organization.TenantId;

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
