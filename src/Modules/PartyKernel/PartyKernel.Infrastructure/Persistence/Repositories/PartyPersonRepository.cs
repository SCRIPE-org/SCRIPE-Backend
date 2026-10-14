using Core.Domain.Specifications;
using Core.Domain.Abstractions;
using Core.Infrastructure.Persistence;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Domain.Specifications;
using PartyKernel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

/// <summary>
/// PartyPerson repository implementation
/// </summary>
public class PartyPersonRepository : Repository<PartyPerson, Guid>, IPartyPersonRepository
{
    public PartyPersonRepository(PartyKernelDbContext context)
    : base(context) { }

    public Task<PartyPerson?> GetByPartyIdAsync(Guid partyId, CancellationToken ct = default) =>
        AsNoTracking().Where(HasActiveParty()).FirstOrDefaultAsync(person => person.PartyId == partyId && !person.IsDeleted, ct);

    public Task<PartyPerson?> GetByPartyIdForUpdateAsync(Guid partyId, CancellationToken ct = default) =>
        DbSet.Where(HasActiveParty()).FirstOrDefaultAsync(person => person.PartyId == partyId && !person.IsDeleted, ct);

    public override async Task<PartyPerson?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await DbSet.Where(person => !person.IsDeleted && !person.PartyNavigation.IsDeleted)
            .FirstOrDefaultAsync(person => person.Id.Equals(id), ct);

    public override async Task<PartyPerson?> GetByIdAsync(Guid id, string[] includes, CancellationToken ct = default)
    {
        var query = DbSet.Where(person => !person.IsDeleted && !person.PartyNavigation.IsDeleted);
        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.FirstOrDefaultAsync(person => person.Id.Equals(id), ct);
    }

    public override async Task<IReadOnlyList<PartyPerson>> GetAllAsync(CancellationToken ct = default) =>
        await DbSet.Where(person => !person.IsDeleted && !person.PartyNavigation.IsDeleted).ToListAsync(ct);

    public override async Task<IReadOnlyList<PartyPerson>> GetAllAsync(string[] includes, CancellationToken ct = default)
    {
        var query = DbSet.Where(person => !person.IsDeleted && !person.PartyNavigation.IsDeleted);
        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.ToListAsync(ct);
    }

    public override async Task<IReadOnlyList<PartyPerson>> FindAsync(Expression<Func<PartyPerson, bool>> predicate, CancellationToken ct = default) =>
        await DbSet.Where(person => !person.IsDeleted && !person.PartyNavigation.IsDeleted).Where(predicate).ToListAsync(ct);

    public override async Task<bool> ExistsAsync(Expression<Func<PartyPerson, bool>> predicate, CancellationToken ct = default) =>
        await DbSet.Where(person => !person.IsDeleted && !person.PartyNavigation.IsDeleted).AnyAsync(predicate, ct);

    public override async Task<int> CountAsync(Expression<Func<PartyPerson, bool>>? predicate = null, CancellationToken ct = default)
    {
        var query = DbSet.Where(person => !person.IsDeleted && !person.PartyNavigation.IsDeleted);
        return predicate is null ? await query.CountAsync(ct) : await query.Where(predicate).CountAsync(ct);
    }

    public override async Task<IReadOnlyList<PartyPerson>> FindAsync(ISpecification<PartyPerson> specification, CancellationToken ct = default) =>
        await DbSet.Where(person => !person.IsDeleted && !person.PartyNavigation.IsDeleted)
            .Where(specification.ToExpression()).ToListAsync(ct);

    public override async Task<bool> ExistsAsync(ISpecification<PartyPerson> specification, CancellationToken ct = default) =>
        await DbSet.Where(person => !person.IsDeleted && !person.PartyNavigation.IsDeleted)
            .AnyAsync(specification.ToExpression(), ct);

    public override async Task<int> CountAsync(ISpecification<PartyPerson> specification, CancellationToken ct = default) =>
        await DbSet.Where(person => !person.IsDeleted && !person.PartyNavigation.IsDeleted)
            .Where(specification.ToExpression()).CountAsync(ct);

    public override IQueryable<PartyPerson> AsQueryable() =>
        DbSet.Where(person => !person.IsDeleted && !person.PartyNavigation.IsDeleted);

    public override IQueryable<PartyPerson> AsNoTracking() => AsQueryable().AsNoTracking();

    public async Task<(IReadOnlyList<PartyPerson> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          CancellationToken ct = default)
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;

        var query = AsNoTracking().Where(HasActiveParty()).Where(new NotDeletedSpec<PartyPerson>());

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new PartyPersonSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
        .OrderByDescending(e => e.CreatedAt)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToListAsync(ct);

        return (items, totalCount);
    }

    private static Expression<Func<PartyPerson, bool>> HasActiveParty() =>
        person => person.PartyNavigation != null && !person.PartyNavigation.IsDeleted;

    public async Task<bool> PartyIdExistsAsync(
        Guid partyId,
        Guid tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default)
    {
        // The DB unique index reserves soft-deleted PartyIds until purge. Ignore repository and
        // tenant query filters only for this existence probe, then apply the authenticated tenant
        // explicitly so a soft-deleted row produces a clean Conflict without widening reads.
        return await DbSet.IgnoreQueryFilters()
            .AnyAsync(e => e.TenantId == tenantId
                && e.PartyId == partyId
                && (!excludeId.HasValue || e.Id != excludeId.Value), ct);
    }
}
