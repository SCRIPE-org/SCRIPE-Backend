using System.Linq.Expressions;

namespace Core.Domain.Abstractions;

/// <summary>
/// Defines a specification that encapsulates a business rule as a queryable expression.
/// Specifications can be composed using And, Or, and Not combinators.
/// </summary>
/// <typeparam name="T">The entity type this specification applies to.</typeparam>
/// <summary>
/// Represents the ISpecification type.
/// </summary>
public interface ISpecification<T>
{
    /// <summary>
    /// Converts the specification into a LINQ expression for IQueryable usage.
    /// </summary>
    Expression<Func<T, bool>> ToExpression();

    /// <summary>
    /// Evaluates the specification against an in-memory entity instance.
    /// </summary>
    bool IsSatisfiedBy(T entity);
}
