using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for send email verification command.
/// Contains fields such as Email.
/// </summary>
public sealed record SendEmailVerificationCommand(string Email)
    : ICommand<OtpSendResponse>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
