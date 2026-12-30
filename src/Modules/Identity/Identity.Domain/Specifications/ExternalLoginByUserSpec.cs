using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="ExternalLogin"/> entities by user ID.
/// </summary>
public sealed class ExternalLoginByUserSpec : Specification<ExternalLogin>
{
    private readonly Guid _userId;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalLoginByUserSpec"/>.
    /// </summary>
    /// <param name="userId">The user identifier to match.</param>
    public ExternalLoginByUserSpec(Guid userId) => _userId = userId;

    /// <summary>
    /// Builds the predicate expression matching external logins linked to the specified user.
    /// </summary>
    /// <returns>An expression matching <see cref="ExternalLogin"/> entities by user ID.</returns>
    public override Expression<Func<ExternalLogin, bool>> ToExpression() =>
        e => e.UserId == _userId;
}
