using Core.Application.Common;
using MediatR;

namespace Core.Application.Messaging;

/// <summary>
/// Command without return value
/// </summary>
public interface ICommand : IRequest<Result>
{
}

/// <summary>
/// Command that returns a value
/// </summary>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>
{
}
