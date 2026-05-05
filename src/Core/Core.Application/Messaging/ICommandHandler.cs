using Core.Application.Common;
using Core.Application.Messaging;

namespace Core.Application.Messaging;

/// <summary>
/// Handles a write command that returns only success or failure.
/// </summary>
/// <typeparam name="TCommand">The command type handled by this handler.</typeparam>
public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand, Result>
    where TCommand : ICommand
{
}

/// <summary>
/// Handles a write command that returns a typed success value.
/// </summary>
/// <typeparam name="TCommand">The command type handled by this handler.</typeparam>
/// <typeparam name="TResponse">The success value type returned by the command.</typeparam>
public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, Result<TResponse>>
    where TCommand : ICommand<TResponse>
{
}
