using Identity.Application.Abstractions;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Response for OTP or magic-link verification during password reset.
/// Returns authorized workspaces, effective strict password policy, and a single-use reset grant token.
/// </summary>
public sealed record AdminVerifyOtpResponse(
    bool IsValid,
    IReadOnlyList<WorkspaceChoiceDto>? Workspaces = null,
    PasswordPolicyDto? PasswordPolicy = null,
    string? ResetGrantToken = null
);
