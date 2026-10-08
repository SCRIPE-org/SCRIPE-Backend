using AstraFlow.Mediator;

namespace Core.Application.Abstractions;

/// <summary>
/// SCRIPE semantic marker for write operations (commands that mutate state).
/// Wraps <see cref="IRequest{TResponse}"/> with a typed <see cref="Core.Application.Common.Result{T}"/>
/// response to enforce the Result pattern for all commands.
///
/// <para>
/// Usage:
/// <code>
/// public sealed record CreateAdminCommand(...) : ICommand&lt;string&gt;;
/// // Returns Result&lt;string&gt; (the encrypted new entity ID)
/// </code>
/// </para>
/// </summary>
/// <typeparam name="TResult">The success value type inside Result&lt;TResult&gt;.</typeparam>
/// <summary>
/// Represents the ICommand type.
/// </summary>
public interface ICommand<TResult> : IRequest<Core.Application.Common.Result<TResult>>;

/// <summary>
/// SCRIPE semantic marker for write operations that return no value.
/// Wraps <see cref="IRequest{TResponse}"/> returning <see cref="Core.Application.Common.Result"/>.
///
/// <para>
/// Usage:
/// <code>
/// public sealed record DeleteAdminCommand(string Id) : ICommand;
/// // Returns Result (success/failure only)
/// </code>
/// </para>
/// </summary>
public interface ICommand : IRequest<Core.Application.Common.Result>;
