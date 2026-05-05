using Core.Application.Common;
using Core.Application.Messaging;

namespace Core.Application.Messaging;

/// <summary>
/// Represents a write operation that returns only success or failure.
/// </summary>
public interface ICommand : IRequest<Result>
{
}

/// <summary>
/// Represents a write operation that returns a typed success value.
/// </summary>
/// <typeparam name="TResponse">The success value type.</typeparam>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>
{
}
