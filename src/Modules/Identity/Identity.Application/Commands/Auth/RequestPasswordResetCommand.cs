using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to request password reset via email OTP.
/// </summary>
public sealed record RequestPasswordResetCommand(string Email) : ICommand<OtpSendResponse>;
