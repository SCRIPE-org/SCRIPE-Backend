using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Admin"/> entities by active/blocked status.
/// </summary>
public sealed class UserStatusSpec : Specification<global::Identity.Domain.Entities.User>
{
    private readonly bool _isActive;

    /// <summary>
    /// Initializes a new instance of <see cref="UserStatusSpec"/>.
    /// </summary>
    /// <param name="isActive">Whether to match active (<c>true</c>) or inactive (<c>false</c>) admins.</param>
    public UserStatusSpec(bool isActive) => _isActive = isActive;

    /// <summary>
    /// Builds the predicate expression filtering admins by active status.
    /// </summary>
    /// <returns>An expression matching <see cref="Admin"/> entities with the requested active state.</returns>
    public override Expression<Func<global::Identity.Domain.Entities.User, bool>> ToExpression() =>
        a => a.IsActive == _isActive;
}
