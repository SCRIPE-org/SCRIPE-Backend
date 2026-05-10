using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to send email verification OTP.
/// </summary>
public sealed record SendEmailVerificationCommand(string Email) : ICommand<OtpSendResponse>;
