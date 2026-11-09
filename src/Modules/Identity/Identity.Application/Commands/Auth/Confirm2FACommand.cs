using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for confirm2 f a command.
/// Contains fields such as AdminId, Code.
/// </summary>
public sealed record Confirm2FACommand(Guid AdminId, string Code)
    : ICommand<bool>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
