using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to request password reset via email OTP.
/// </summary>
public sealed record RequestPasswordResetCommand(string Email) : IRequest<Result<OtpSendResponse>>;
