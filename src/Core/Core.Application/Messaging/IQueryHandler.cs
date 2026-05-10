using Core.Application.Common;
using AstraFlow.Mediator;

namespace Core.Application.Cqrs;

/// <summary>
/// Handles a read query that returns a typed success value.
/// </summary>
/// <typeparam name="TQuery">The query type handled by this handler.</typeparam>
/// <typeparam name="TResponse">The success value type returned by the query.</typeparam>
public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>
{
}
