using Core.Application.Common;
using Core.Application.Messaging;

namespace Core.Application.Messaging;

/// <summary>
/// Represents a read operation that returns data without changing state.
/// </summary>
/// <typeparam name="TResponse">The success value type returned by the query.</typeparam>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>
{
}
