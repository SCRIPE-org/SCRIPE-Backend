using Core.Application.Common;

namespace Identity.Application.Services;

/// <summary>
/// Result of an account setup email resend attempt.
/// </summary>
public sealed record AccountSetupResendResult(
    bool Success,
    bool EmailSent,
    string MaskedEmail,
    int? CooldownRemainingSeconds,
    string Message,
    string? ErrorCode = null,
    ErrorType ErrorType = ErrorType.Validation
);
