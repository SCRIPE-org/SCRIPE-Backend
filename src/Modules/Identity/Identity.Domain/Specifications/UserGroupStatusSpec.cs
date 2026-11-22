using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="UserGroup"/> entities by active status.
/// </summary>
public sealed class UserGroupStatusSpec : Specification<UserGroup>
{
    private readonly bool _isActive;

    /// <summary>
    /// Initializes a new instance of <see cref="UserGroupStatusSpec"/>.
    /// </summary>
    /// <param name="isActive">Whether to match active (<c>true</c>) or inactive (<c>false</c>) groups.</param>
    public UserGroupStatusSpec(bool isActive) => _isActive = isActive;

    /// <summary>
    /// Builds the predicate expression matching user groups by active status.
    /// </summary>
    /// <returns>An expression matching <see cref="UserGroup"/> entities with the requested active state.</returns>
    public override Expression<Func<UserGroup, bool>> ToExpression() =>
        g => g.IsActive == _isActive;
}
