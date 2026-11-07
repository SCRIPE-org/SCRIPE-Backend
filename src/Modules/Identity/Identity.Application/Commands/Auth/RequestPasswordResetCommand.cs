using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for request password reset command.
/// Contains fields such as Email.
/// </summary>
public sealed record RequestPasswordResetCommand(string Email) : ICommand<OtpSendResponse>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
