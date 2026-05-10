using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to send phone verification OTP.
/// </summary>
public sealed record SendPhoneVerificationCommand(string PhoneNumber) : ICommand<OtpSendResponse>;
