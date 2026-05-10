using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to reset password using OTP code.
/// </summary>
public sealed record ResetPasswordWithOtpCommand(string Email, string Code, string NewPassword)
    : ICommand;
