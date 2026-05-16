using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to request password reset for an Admin account via OTP email.
/// Separate from user password reset — targets the Admins table, not Users.
/// TenantId (encrypted) is optional — if provided, scopes the lookup to that tenant only.
/// </summary>
public sealed record AdminRequestPasswordResetCommand(string Email, string? TenantId = null) : IRequest<Result<OtpSendResponse>>;

/// <summary>
/// Command to reset an Admin's password using OTP code.
/// Targets the Admins table — separate from the user reset flow.
/// TenantId (encrypted) is optional — if provided, scopes the lookup to that tenant only.
/// </summary>
public sealed record AdminResetPasswordWithOtpCommand(
    string Email,
    string Code,
    string NewPassword,
    string? TenantId = null
) : IRequest<Result>;
