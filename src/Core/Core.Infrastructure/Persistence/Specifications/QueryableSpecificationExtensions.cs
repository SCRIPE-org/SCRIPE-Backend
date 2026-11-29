using Ardalis.Specification;
using Ardalis.Specification.EntityFrameworkCore;

namespace Core.Infrastructure.Persistence.Specifications;

/// <summary>
/// Extension methods for applying Ardalis.Specification to EF Core IQueryable.
/// </summary>
public static class QueryableSpecificationExtensions
{
    public static IQueryable<T> WithQuerySpecification<T>(
        this IQueryable<T> query,
        ISpecification<T> specification
    )
        where T : class
    {
        return SpecificationEvaluator.Default.GetQuery(query, specification);
    }

    public static IQueryable<TResult> WithQuerySpecification<T, TResult>(
        this IQueryable<T> query,
        ISpecification<T, TResult> specification
    )
        where T : class
    {
        return SpecificationEvaluator.Default.GetQuery(query, specification);
    }
}
