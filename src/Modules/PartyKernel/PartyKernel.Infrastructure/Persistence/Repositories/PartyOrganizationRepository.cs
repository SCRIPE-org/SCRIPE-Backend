using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Domain.Specifications;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

/// <summary>
/// PartyOrganization repository implementation
/// </summary>
public class PartyOrganizationRepository
    : Repository<PartyOrganization, Guid>,
        IPartyOrganizationRepository
{
    public PartyOrganizationRepository(PartyKernelDbContext context)
        : base(context) { }

    public Task<PartyOrganization?> GetByPartyIdAsync(
        Guid partyId,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .Where(HasActiveParty())
            .FirstOrDefaultAsync(
                organization => organization.PartyId == partyId && !organization.IsDeleted,
                ct
            );

    public Task<PartyOrganization?> GetByPartyIdForUpdateAsync(
        Guid partyId,
        CancellationToken ct = default
    ) =>
        DbSet
            .Where(HasActiveParty())
            .FirstOrDefaultAsync(
                organization => organization.PartyId == partyId && !organization.IsDeleted,
                ct
            );

    public Task<PartyOrganization?> GetLookupByIdAsync(Guid id, CancellationToken ct = default) =>
        DbSet
            .AsNoTracking()
            .Where(HasCoherentActiveParty())
            .FirstOrDefaultAsync(organization => organization.Id == id, ct);

    public override async Task<PartyOrganization?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.PartyNavigation.IsDeleted
            )
            .FirstOrDefaultAsync(organization => organization.Id.Equals(id), ct);

    public override async Task<PartyOrganization?> GetByIdAsync(
        Guid id,
        string[] includes,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(organization =>
            !organization.IsDeleted && !organization.PartyNavigation.IsDeleted
        );
        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.FirstOrDefaultAsync(organization => organization.Id.Equals(id), ct);
    }

    public override async Task<IReadOnlyList<PartyOrganization>> GetAllAsync(
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.PartyNavigation.IsDeleted
            )
            .ToListAsync(ct);

    public override async Task<IReadOnlyList<PartyOrganization>> GetAllAsync(
        string[] includes,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(organization =>
            !organization.IsDeleted && !organization.PartyNavigation.IsDeleted
        );
        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.ToListAsync(ct);
    }

    public override async Task<IReadOnlyList<PartyOrganization>> FindAsync(
        Expression<Func<PartyOrganization, bool>> predicate,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.PartyNavigation.IsDeleted
            )
            .Where(predicate)
            .ToListAsync(ct);

    public override async Task<bool> ExistsAsync(
        Expression<Func<PartyOrganization, bool>> predicate,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.PartyNavigation.IsDeleted
            )
            .AnyAsync(predicate, ct);

    public override async Task<int> CountAsync(
        Expression<Func<PartyOrganization, bool>>? predicate = null,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(organization =>
            !organization.IsDeleted && !organization.PartyNavigation.IsDeleted
        );
        return predicate is null
            ? await query.CountAsync(ct)
            : await query.Where(predicate).CountAsync(ct);
    }

    public override async Task<IReadOnlyList<PartyOrganization>> FindAsync(
        ISpecification<PartyOrganization> specification,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.PartyNavigation.IsDeleted
            )
            .Where(specification.ToExpression())
            .ToListAsync(ct);

    public override async Task<bool> ExistsAsync(
        ISpecification<PartyOrganization> specification,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.PartyNavigation.IsDeleted
            )
            .AnyAsync(specification.ToExpression(), ct);

    public override async Task<int> CountAsync(
        ISpecification<PartyOrganization> specification,
        CancellationToken ct = default
    ) =>
        await DbSet
            .Where(organization =>
                !organization.IsDeleted && !organization.PartyNavigation.IsDeleted
            )
            .Where(specification.ToExpression())
            .CountAsync(ct);

    public override IQueryable<PartyOrganization> AsQueryable() =>
        DbSet.Where(organization =>
            !organization.IsDeleted && !organization.PartyNavigation.IsDeleted
        );

    public override IQueryable<PartyOrganization> AsNoTracking() => AsQueryable().AsNoTracking();

    public Task<(IReadOnlyList<PartyOrganization> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, null, ct);

    public async Task<(IReadOnlyList<PartyOrganization> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? partyId,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking()
            .Where(HasActiveParty())
            .Where(new NotDeletedSpec<PartyOrganization>());

        if (partyId.HasValue && partyId.Value != Guid.Empty)
        {
            query = query.Where(e => e.PartyId == partyId.Value);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new PartyOrganizationSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<PartyOrganization> Items, int TotalCount)> GetLookupPagedAsync(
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
            .Where(HasCoherentActiveParty())
            .Where(new NotDeletedSpec<PartyOrganization>());

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(new PartyOrganizationSearchSpec(search.Trim()));
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(organization => organization.CreatedAt)
            .ThenBy(organization => organization.PartyId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, totalCount);
    }

    private static Expression<Func<PartyOrganization, bool>> HasActiveParty() =>
        organization =>
            organization.PartyNavigation != null && !organization.PartyNavigation.IsDeleted;

    private static Expression<Func<PartyOrganization, bool>> HasCoherentActiveParty() =>
        organization =>
            organization.PartyNavigation != null
            && !organization.PartyNavigation.IsDeleted
            && organization.IsActive
            && organization.PartyNavigation.IsActive
            && organization.PartyNavigation.Type == PartyKernel.Domain.Enums.PartyType.Organization
            && organization.PartyNavigation.TenantId == organization.TenantId;

    public async Task<bool> PartyIdExistsAsync(
        Guid partyId,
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
                    && e.PartyId == partyId
                    && (!excludeId.HasValue || e.Id != excludeId.Value),
                ct
            );
    }
}
