using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="AdminRole"/> entities by admin ID.
/// </summary>
public sealed class UserRoleByUserSpec : Specification<UserRole>
{
    private readonly Guid _adminId;

    /// <summary>
    /// Initializes a new instance of <see cref="UserRoleByUserSpec"/>.
    /// </summary>
    /// <param name="adminId">The admin identifier to match.</param>
    public UserRoleByUserSpec(Guid adminId) => _adminId = adminId;

    /// <summary>
    /// Builds the predicate expression matching role assignments for the specified admin.
    /// </summary>
    /// <returns>An expression matching <see cref="AdminRole"/> entities by admin ID.</returns>
    public override Expression<Func<UserRole, bool>> ToExpression() => ar => ar.UserId == _adminId;
}
