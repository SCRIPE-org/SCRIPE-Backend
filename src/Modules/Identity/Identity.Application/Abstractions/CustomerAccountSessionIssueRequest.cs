using Identity.Domain.Entities;

namespace Identity.Application.Abstractions;

/// <summary>
/// Parameters controlling customer account session and token issuance across all customer authentication channels.
/// </summary>
public sealed record CustomerAccountSessionIssueRequest(
    CustomerAccount CustomerAccount,
    bool StaySignedIn = false,
    string? DeviceInfo = null,
    string? IpAddress = null,
    RefreshToken? ReplaceRefreshToken = null,
    string ReplaceReason = "Token rotated",
    bool EnforceMfaChallenge = false,
    bool TrustIdpMfa = false,
    bool MfaSatisfied = false,
    string TwoFactorSource = "customer_account:login",
    DateTimeOffset? IssuedAtUtc = null,
    bool CheckPasswordExpiry = false,
    bool EnforceConcurrentSessionLimit = true,
    bool CommitUnitOfWork = true,
    bool ForceMustChangePasswordFalse = false,
    bool RecordLoginActivity = false,
    DateTime? AbsoluteExpiresAtOverride = null
);
