using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Microsoft.EntityFrameworkCore;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// Generic repository implementation using Entity Framework Core.
/// Provides standard CRUD operations with soft delete support.
/// </summary>
/// <typeparam name="TEntity">Entity type</typeparam>
/// <typeparam name="TId">Entity ID type</typeparam>
/// <summary>
/// Represents the Repository type.
/// </summary>
public class Repository<TEntity, TId> : IRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : struct
{
    protected readonly DbContext Context;
    protected readonly DbSet<TEntity> DbSet;

    public Repository(DbContext context)
    {
        Context = context;
        DbSet = context.Set<TEntity>();
    }

    #region Read Operations

    public virtual async Task<TEntity?> GetByIdAsync(TId id, CancellationToken ct = default)
    {
        return await DbSet.Where(e => !e.IsDeleted).FirstOrDefaultAsync(e => e.Id.Equals(id), ct);
    }

    public virtual async Task<TEntity?> GetByIdAsync(
        TId id,
        string[] includes,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(e => !e.IsDeleted);

        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.FirstOrDefaultAsync(e => e.Id.Equals(id), ct);
    }

    public virtual async Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken ct = default)
    {
        return await DbSet.Where(e => !e.IsDeleted).ToListAsync(ct);
    }

    public virtual async Task<IReadOnlyList<TEntity>> GetAllAsync(
        string[] includes,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(e => !e.IsDeleted);

        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.ToListAsync(ct);
    }

    public virtual async Task<IReadOnlyList<TEntity>> FindAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken ct = default
    )
    {
        return await DbSet.Where(e => !e.IsDeleted).Where(predicate).ToListAsync(ct);
    }

    public virtual async Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken ct = default
    )
    {
        return await DbSet.Where(e => !e.IsDeleted).AnyAsync(predicate, ct);
    }

    public virtual async Task<int> CountAsync(
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken ct = default
    )
    {
        var query = DbSet.Where(e => !e.IsDeleted);

        if (predicate != null)
        {
            query = query.Where(predicate);
        }

        return await query.CountAsync(ct);
    }

    #endregion

    #region Specification Overloads

    public virtual async Task<IReadOnlyList<TEntity>> FindAsync(
        ISpecification<TEntity> spec,
        CancellationToken ct = default
    )
    {
        return await DbSet.Where(e => !e.IsDeleted).Where(spec.ToExpression()).ToListAsync(ct);
    }

    public virtual async Task<bool> ExistsAsync(
        ISpecification<TEntity> spec,
        CancellationToken ct = default
    )
    {
        return await DbSet.Where(e => !e.IsDeleted).AnyAsync(spec.ToExpression(), ct);
    }

    public virtual async Task<int> CountAsync(
        ISpecification<TEntity> spec,
        CancellationToken ct = default
    )
    {
        return await DbSet.Where(e => !e.IsDeleted).Where(spec.ToExpression()).CountAsync(ct);
    }

    #endregion

    #region Write Operations

    public virtual async Task<TEntity> AddAsync(TEntity entity, CancellationToken ct = default)
    {
        await DbSet.AddAsync(entity, ct);
        return entity;
    }

    public virtual async Task AddRangeAsync(
        IEnumerable<TEntity> entities,
        CancellationToken ct = default
    )
    {
        await DbSet.AddRangeAsync(entities, ct);
    }

    public virtual void Update(TEntity entity)
    {
        DbSet.Update(entity);
    }

    public virtual void UpdateRange(IEnumerable<TEntity> entities)
    {
        DbSet.UpdateRange(entities);
    }

    public virtual void Delete(TEntity entity)
    {
        DbSet.Remove(entity);
    }

    public virtual void DeleteRange(IEnumerable<TEntity> entities)
    {
        DbSet.RemoveRange(entities);
    }

    #endregion

    #region Queryable

    public virtual IQueryable<TEntity> AsQueryable()
    {
        return DbSet.Where(e => !e.IsDeleted);
    }

    public virtual IQueryable<TEntity> AsNoTracking()
    {
        return DbSet.Where(e => !e.IsDeleted).AsNoTracking();
    }

    public virtual IQueryable<TEntity> AsQueryableIgnoreFilters()
    {
        return DbSet.IgnoreQueryFilters().Where(e => !e.IsDeleted);
    }

    public virtual IQueryable<TEntity> AsNoTrackingIgnoreFilters()
    {
        return DbSet.IgnoreQueryFilters().Where(e => !e.IsDeleted).AsNoTracking();
    }

    #endregion
}
