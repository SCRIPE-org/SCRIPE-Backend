using System.Linq.Expressions;

namespace Core.Domain.Abstractions.Specifications;

/// <summary>
/// ExpressionVisitor that replaces one ParameterExpression with another.
/// Used by combinators to rebind expression parameters when merging two expressions.
/// </summary>
internal sealed class ParameterReplacer : ExpressionVisitor
{
    private readonly ParameterExpression _oldParameter;
    private readonly ParameterExpression _newParameter;

    public ParameterReplacer(ParameterExpression oldParameter, ParameterExpression newParameter)
    {
        _oldParameter = oldParameter;
        _newParameter = newParameter;
    }

    protected override Expression VisitParameter(ParameterExpression node) =>
        node == _oldParameter ? _newParameter : base.VisitParameter(node);
}
