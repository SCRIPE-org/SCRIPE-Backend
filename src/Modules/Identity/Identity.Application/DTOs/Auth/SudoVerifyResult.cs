namespace Identity.Application.DTOs.Auth;

/// <summary>Response for POST /auth/passkeys/sudo-verify</summary>
public sealed record SudoVerifyResult(
    string SudoToken,
    DateTime ExpiresAt,
    bool Verified = true,
    int ExpiresInSeconds = 900,
    string MethodUsed = "passkey",
    string? MandatoryFactorPolicy = null
);
