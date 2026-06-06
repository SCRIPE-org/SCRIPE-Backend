namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Response for OTP send operations.
/// </summary>
public sealed record OtpSendResponse(bool Sent, string? Message, int? RetryAfterSeconds);

/// <summary>
/// Response for OTP verification during password reset.
/// Returns the list of workspaces so the frontend can offer a picker for multi-tenant accounts.
/// </summary>
public sealed record AdminVerifyOtpResponse(
    bool IsValid,
    IReadOnlyList<WorkspaceChoiceDto>? Workspaces = null
);
