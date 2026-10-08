using System.Linq.Expressions;
using Core.Domain.Abstractions.Specifications;

namespace Core.Domain.Abstractions;

/// <summary>
/// Abstract base class for specifications. Provides And/Or/Not combinators
/// and an implicit conversion to Expression for seamless IQueryable integration.
/// </summary>
/// <typeparam name="T">The entity type this specification applies to.</typeparam>
/// <summary>
/// Represents the Specification type.
/// </summary>
public abstract class Specification<T> : ISpecification<T>
{
    /// <summary>
    /// Defines utility methods and parameters for the public component within the identity, billing, or system layers.
    /// </summary>
    public abstract Expression<Func<T, bool>> ToExpression();

    /// <summary>
    /// Evaluates the specification against an in-memory entity instance.
    /// Compiles the expression on each call â€” use sparingly outside of IQueryable.
    /// </summary>
    public bool IsSatisfiedBy(T entity) => ToExpression().Compile()(entity);

    /// <summary>
    /// Combines this specification with another using logical AND.
    /// </summary>
    public Specification<T> And(Specification<T> other) => new AndSpecification<T>(this, other);

    /// <summary>
    /// Combines this specification with another using logical OR.
    /// </summary>
    public Specification<T> Or(Specification<T> other) => new OrSpecification<T>(this, other);

    /// <summary>
    /// Negates this specification.
    /// </summary>
    public Specification<T> Not() => new NotSpecification<T>(this);

    /// <summary>
    /// Implicit conversion to Expression â€” allows specs to be passed directly to .Where().
    /// Usage: query.Where(new MySpec())
    /// </summary>
    public static implicit operator Expression<Func<T, bool>>(Specification<T> specification) =>
        specification.ToExpression();
}
