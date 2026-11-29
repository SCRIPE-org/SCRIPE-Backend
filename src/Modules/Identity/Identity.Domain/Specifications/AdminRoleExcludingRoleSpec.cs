using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters non-deleted <see cref="AdminRole"/> entities excluding a specific role.
/// </summary>
public sealed class AdminRoleExcludingRoleSpec : Specification<AdminRole>
{
    private readonly Guid _excludedRoleId;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminRoleExcludingRoleSpec"/>.
    /// </summary>
    /// <param name="excludedRoleId">The role identifier to exclude from results.</param>
    public AdminRoleExcludingRoleSpec(Guid excludedRoleId) => _excludedRoleId = excludedRoleId;

    /// <summary>
    /// Builds the predicate expression matching non-deleted admin role assignments excluding the specified role.
    /// </summary>
    /// <returns>An expression matching <see cref="AdminRole"/> entities other than the excluded role.</returns>
    public override Expression<Func<AdminRole, bool>> ToExpression() =>
        ar => !ar.IsDeleted && ar.RoleId != _excludedRoleId;
}
