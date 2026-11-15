using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="ExternalLogin"/> entities by admin ID.
/// </summary>
public sealed class ExternalLoginByAdminSpec : Specification<ExternalLogin>
{
    private readonly Guid _adminId;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalLoginByAdminSpec"/>.
    /// </summary>
    /// <param name="adminId">The admin identifier to match.</param>
    public ExternalLoginByAdminSpec(Guid adminId) => _adminId = adminId;

    /// <summary>
    /// Builds the predicate expression matching external logins linked to the specified admin.
    /// </summary>
    /// <returns>An expression matching <see cref="ExternalLogin"/> entities by admin ID.</returns>
    public override Expression<Func<ExternalLogin, bool>> ToExpression() =>
        e => e.AdminId == _adminId;
}
