using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for reset password with otp command.
/// Contains fields such as Email.
/// </summary>
public sealed record ResetPasswordWithOtpCommand(string Email, string Code, string NewPassword)
    : ICommand;
