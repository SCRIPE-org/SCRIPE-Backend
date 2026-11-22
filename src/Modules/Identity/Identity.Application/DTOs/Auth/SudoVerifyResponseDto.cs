namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Cryptographic session-bound Sudo ticket response returned upon successful step-up verification.
/// </summary>
public sealed record SudoVerifyResponseDto(
    bool IsActive,
    string SudoToken,
    DateTime ExpiresAtUtc,
    string MethodUsed,
    int ExpiresInSeconds,
    string MandatoryFactorPolicy
);
