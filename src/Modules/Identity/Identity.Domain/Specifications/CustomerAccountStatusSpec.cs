using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="CustomerAccount"/> entities by active/blocked status.
/// </summary>
public sealed class CustomerAccountStatusSpec : Specification<CustomerAccount>
{
    private readonly bool _isActive;

    /// <summary>
    /// Initializes a new instance of <see cref="CustomerAccountStatusSpec"/>.
    /// </summary>
    /// <param name="isActive">Whether to match active (<c>true</c>) or inactive (<c>false</c>) customer accounts.</param>
    public CustomerAccountStatusSpec(bool isActive) => _isActive = isActive;

    /// <summary>
    /// Builds the predicate expression matching customer accounts by active status.
    /// </summary>
    /// <returns>An expression matching <see cref="CustomerAccount"/> entities with the requested active state.</returns>
    public override Expression<Func<CustomerAccount, bool>> ToExpression() =>
        u => u.IsActive == _isActive;
}
