using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="AdminRole"/> entities that are active, not deleted, and not expired.
/// </summary>
public sealed class ActiveAdminRoleSpec : Specification<AdminRole>
{
    private readonly DateTime _now;

    /// <summary>
    /// Initializes a new instance of <see cref="ActiveAdminRoleSpec"/>.
    /// </summary>
    /// <param name="now">Optional UTC reference timestamp; defaults to <see cref="DateTime.UtcNow"/>.</param>
    public ActiveAdminRoleSpec(DateTime? now = null) => _now = now ?? DateTime.UtcNow;

    /// <summary>
    /// Builds the predicate expression matching active, non-expired admin role assignments.
    /// </summary>
    /// <returns>An expression matching active <see cref="AdminRole"/> entities.</returns>
    public override Expression<Func<AdminRole, bool>> ToExpression() =>
        ar => ar.IsActive && !ar.IsDeleted && (!ar.ExpiresAt.HasValue || ar.ExpiresAt.Value > _now);
}
