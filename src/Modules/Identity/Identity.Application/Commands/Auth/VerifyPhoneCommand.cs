using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for verify phone command.
/// Contains fields such as PhoneNumber.
/// </summary>
public sealed record VerifyPhoneCommand(string PhoneNumber, string Code)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
