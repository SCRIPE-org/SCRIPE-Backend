using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="AdminRole"/> entities by admin ID.
/// </summary>
public sealed class AdminRoleByAdminSpec : Specification<AdminRole>
{
    private readonly Guid _adminId;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminRoleByAdminSpec"/>.
    /// </summary>
    /// <param name="adminId">The admin identifier to match.</param>
    public AdminRoleByAdminSpec(Guid adminId) => _adminId = adminId;

    /// <summary>
    /// Builds the predicate expression matching role assignments for the specified admin.
    /// </summary>
    /// <returns>An expression matching <see cref="AdminRole"/> entities by admin ID.</returns>
    public override Expression<Func<AdminRole, bool>> ToExpression() =>
        ar => ar.AdminId == _adminId;
}
