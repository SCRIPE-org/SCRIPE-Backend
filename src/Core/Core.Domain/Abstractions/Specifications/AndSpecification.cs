using System.Linq.Expressions;

namespace Core.Domain.Abstractions.Specifications;

/// <summary>
/// Combines two specifications using logical AND.
/// Both conditions must be true for the specification to be satisfied.
/// </summary>
internal sealed class AndSpecification<T> : Specification<T>
{
    private readonly Specification<T> _left;
    private readonly Specification<T> _right;

    public AndSpecification(Specification<T> left, Specification<T> right)
    {
        _left = left;
        _right = right;
    }

    public override Expression<Func<T, bool>> ToExpression()
    {
        var leftExpr = _left.ToExpression();
        var rightExpr = _right.ToExpression();

        var parameter = Expression.Parameter(typeof(T), "x");

        var leftBody = new ParameterReplacer(leftExpr.Parameters[0], parameter).Visit(
            leftExpr.Body
        );
        var rightBody = new ParameterReplacer(rightExpr.Parameters[0], parameter).Visit(
            rightExpr.Body
        );

        return Expression.Lambda<Func<T, bool>>(Expression.AndAlso(leftBody, rightBody), parameter);
    }
}
