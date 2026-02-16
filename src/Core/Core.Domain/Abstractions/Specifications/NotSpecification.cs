using System.Linq.Expressions;

namespace Core.Domain.Abstractions.Specifications;

/// <summary>
/// Negates a specification. The specification is satisfied when the inner specification is NOT satisfied.
/// </summary>
internal sealed class NotSpecification<T> : Specification<T>
{
    private readonly Specification<T> _inner;

    public NotSpecification(Specification<T> inner)
    {
        _inner = inner;
    }

    public override Expression<Func<T, bool>> ToExpression()
    {
        var innerExpr = _inner.ToExpression();
        var parameter = Expression.Parameter(typeof(T), "x");

        var body = new ParameterReplacer(innerExpr.Parameters[0], parameter).Visit(innerExpr.Body);

        return Expression.Lambda<Func<T, bool>>(Expression.Not(body), parameter);
    }
}
