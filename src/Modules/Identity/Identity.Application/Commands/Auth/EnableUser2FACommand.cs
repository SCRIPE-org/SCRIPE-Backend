using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for enable user2 f a command.
/// Contains fields such as UserId.
/// </summary>
public sealed record EnableUser2FACommand(Guid UserId)
    : ICommand<Enable2FAResult>,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
