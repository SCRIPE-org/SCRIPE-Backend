namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Verification outcome returned when validating a session-bound X-Sudo-Token or explicit step-up ticket.
/// </summary>
public sealed record SudoValidationOutcome(
    bool IsValid,
    string? FailureCode,
    string? FailureMessage,
    string? MethodUsed,
    DateTime? ExpiresAtUtc
);
