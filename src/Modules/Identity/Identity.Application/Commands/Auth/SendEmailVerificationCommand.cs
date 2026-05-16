using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to send email verification OTP.
/// </summary>
public sealed record SendEmailVerificationCommand(string Email) : IRequest<Result<OtpSendResponse>>;
