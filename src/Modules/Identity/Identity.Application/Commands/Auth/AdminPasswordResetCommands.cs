using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to request password reset for an Admin account.
/// Supports two delivery methods:
///   - "otp"        → 6-digit OTP sent by email (default)
///   - "magic-link" → Passwordless reset link sent by email
/// Separate from user password reset — targets the Admins table, not Users.
/// TenantId (encrypted) is optional — if provided, scopes the lookup to that tenant only.
/// </summary>
public sealed record AdminRequestPasswordResetCommand(
    string Email,
    string? TenantId = null,
    string Method = "otp"
) : ICommand<OtpSendResponse>;

/// <summary>
/// Command to verify an OTP code during admin password reset.
/// Returns the list of workspaces the email is associated with (for multi-tenant scoping).
/// </summary>
public sealed record AdminVerifyResetOtpCommand(
    string Email,
    string Code
) : ICommand<AdminVerifyOtpResponse>;

/// <summary>
/// Command to reset an Admin's password using OTP code.
/// Targets the Admins table — separate from the user reset flow.
/// TenantIds (encrypted) is optional:
///   - null / empty → reset password for ALL workspaces associated with the email
///   - populated    → reset password for the specified workspaces only (multi-select)
/// </summary>
public sealed record AdminResetPasswordWithOtpCommand(
    string Email,
    string Code,
    string NewPassword,
    string[]? TenantIds = null
) : ICommand;
