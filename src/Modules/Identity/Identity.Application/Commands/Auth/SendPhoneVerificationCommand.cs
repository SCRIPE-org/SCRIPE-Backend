using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to send phone verification OTP.
/// </summary>
public sealed record SendPhoneVerificationCommand(string PhoneNumber) : IRequest<Result<OtpSendResponse>>;
