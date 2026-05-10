using Core.Application.Common;
using AstraFlow.Mediator;

namespace Core.Application.Cqrs;

/// <summary>
/// Represents a read operation that returns data without changing state.
/// </summary>
/// <typeparam name="TResponse">The success value type returned by the query.</typeparam>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>
{
}
