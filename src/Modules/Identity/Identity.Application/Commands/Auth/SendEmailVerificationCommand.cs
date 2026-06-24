using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for send email verification command.
/// Contains fields such as Email.
/// </summary>
public sealed record SendEmailVerificationCommand(string Email) : ICommand<OtpSendResponse>;
