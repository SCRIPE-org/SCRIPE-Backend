using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for admin request password reset command.
/// Contains fields such as Email, TenantId, Method, Email.
/// </summary>
public sealed record AdminRequestPasswordResetCommand(
    string Email,
    string? TenantId = null,
    string Method = "otp"
) : ICommand<OtpSendResponse>;

/// <summary>
/// Command payload record used to execute state changes for admin verify reset otp command.
/// Contains fields such as Email, Code, Email, Code.
/// </summary>
public sealed record AdminVerifyResetOtpCommand(
    string Email,
    string Code
) : ICommand<AdminVerifyOtpResponse>;

/// <summary>
/// Command payload record used to execute state changes for admin reset password with otp command.
/// Contains fields such as Email, Code, NewPassword.
/// </summary>
public sealed record AdminResetPasswordWithOtpCommand(
    string Email,
    string Code,
    string NewPassword,
    string[]? TenantIds = null
) : ICommand;
