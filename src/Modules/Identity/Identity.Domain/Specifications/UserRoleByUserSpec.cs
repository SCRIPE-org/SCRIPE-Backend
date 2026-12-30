using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="UserRole"/> entities by user ID.
/// </summary>
public sealed class UserRoleByUserSpec : Specification<UserRole>
{
    private readonly Guid _userId;

    /// <summary>
    /// Initializes a new instance of <see cref="UserRoleByUserSpec"/>.
    /// </summary>
    /// <param name="userId">The user identifier to match.</param>
    public UserRoleByUserSpec(Guid userId) => _userId = userId;

    /// <summary>
    /// Builds the predicate expression matching role assignments for the specified user.
    /// </summary>
    /// <returns>An expression matching <see cref="UserRole"/> entities by user ID.</returns>
    public override Expression<Func<UserRole, bool>> ToExpression() => ar => ar.UserId == _userId;
}
