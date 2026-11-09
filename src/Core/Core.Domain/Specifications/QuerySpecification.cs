namespace Core.Domain.Specifications;

/// <summary>
/// Base query specification backed by Ardalis.Specification.
/// Used for constructing EF Core queries with filtering, sorting, pagination, includes, and projection
/// without colliding with Core.Domain.Abstractions.Specification.
/// </summary>
public abstract class QuerySpecification<T> : Ardalis.Specification.Specification<T> { }

/// <summary>
/// Base query specification with result projection backed by Ardalis.Specification.
/// </summary>
public abstract class QuerySpecification<T, TResult>
    : Ardalis.Specification.Specification<T, TResult> { }
