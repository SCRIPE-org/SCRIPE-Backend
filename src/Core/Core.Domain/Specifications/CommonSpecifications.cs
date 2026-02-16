using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Core.Domain.Specifications;

// ─── Soft Delete ────────────────────────────────────────────────

/// <summary>
/// Filters to entities that are NOT soft-deleted.
/// Replaces: .Where(e => !e.IsDeleted)
/// </summary>
public sealed class NotDeletedSpec<T> : Specification<T>
    where T : Entity<Guid>
{
    public override Expression<Func<T, bool>> ToExpression() => e => !e.IsDeleted;
}

/// <summary>
/// Filters to entities that ARE soft-deleted.
/// </summary>
public sealed class IsDeletedSpec<T> : Specification<T>
    where T : Entity<Guid>
{
    public override Expression<Func<T, bool>> ToExpression() => e => e.IsDeleted;
}

// ─── Active Status ──────────────────────────────────────────────

/// <summary>
/// Filters to entities that are active.
/// Replaces: .Where(e => e.IsActive)
/// </summary>
public sealed class IsActiveSpec<T> : Specification<T>
    where T : Entity<Guid>
{
    public override Expression<Func<T, bool>> ToExpression() => e => e.IsActive;
}

/// <summary>
/// Filters to entities that are active AND not deleted.
/// Combines the two most common base filters.
/// </summary>
public sealed class ActiveAndNotDeletedSpec<T> : Specification<T>
    where T : Entity<Guid>
{
    public override Expression<Func<T, bool>> ToExpression() => e => e.IsActive && !e.IsDeleted;
}

// ─── Auditable Date Ranges ──────────────────────────────────────

/// <summary>
/// Filters to entities created on or after a given date.
/// Replaces: .Where(e => e.CreatedAt >= since)
/// </summary>
public sealed class CreatedAfterSpec<T> : Specification<T>
    where T : AuditableEntity<Guid>
{
    private readonly DateTime _since;

    public CreatedAfterSpec(DateTime since) => _since = since;

    public override Expression<Func<T, bool>> ToExpression() => e => e.CreatedAt >= _since;
}

/// <summary>
/// Filters to entities created on or before a given date.
/// Replaces: .Where(e => e.CreatedAt <= until)
/// </summary>
public sealed class CreatedBeforeSpec<T> : Specification<T>
    where T : AuditableEntity<Guid>
{
    private readonly DateTime _until;

    public CreatedBeforeSpec(DateTime until) => _until = until;

    public override Expression<Func<T, bool>> ToExpression() => e => e.CreatedAt <= _until;
}

/// <summary>
/// Filters to entities created within a date range (inclusive).
/// Combines CreatedAfter and CreatedBefore.
/// </summary>
public sealed class CreatedBetweenSpec<T> : Specification<T>
    where T : AuditableEntity<Guid>
{
    private readonly DateTime _from;
    private readonly DateTime _to;

    public CreatedBetweenSpec(DateTime from, DateTime to)
    {
        _from = from;
        _to = to;
    }

    public override Expression<Func<T, bool>> ToExpression() =>
        e => e.CreatedAt >= _from && e.CreatedAt <= _to;
}

// ─── Identity ───────────────────────────────────────────────────

/// <summary>
/// Filters to an entity with a specific ID.
/// Replaces: .Where(e => e.Id == id)
/// </summary>
public sealed class ByIdSpec<T> : Specification<T>
    where T : Entity<Guid>
{
    private readonly Guid _id;

    public ByIdSpec(Guid id) => _id = id;

    public override Expression<Func<T, bool>> ToExpression() => e => e.Id == _id;
}

/// <summary>
/// Filters to entities whose IDs are in a given set.
/// Replaces: .Where(e => ids.Contains(e.Id))
/// </summary>
public sealed class ByIdsSpec<T> : Specification<T>
    where T : Entity<Guid>
{
    private readonly HashSet<Guid> _ids;

    public ByIdsSpec(IEnumerable<Guid> ids) => _ids = ids.ToHashSet();

    public override Expression<Func<T, bool>> ToExpression() => e => _ids.Contains(e.Id);
}
