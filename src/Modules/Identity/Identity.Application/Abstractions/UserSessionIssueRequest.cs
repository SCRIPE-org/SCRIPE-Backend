using Identity.Domain.Entities;

namespace Identity.Application.Abstractions;

/// <summary>
/// Parameters controlling administrator session and token issuance across all authentication channels.
/// </summary>
public sealed record UserSessionIssueRequest(
    global::Identity.Domain.Entities.User Admin,
    global::Identity.Domain.Entities.User? PreloadedAdminWithRoles = null,
    bool StaySignedIn = false,
    string? DeviceInfo = null,
    string? IpAddress = null,
    RefreshToken? ReplaceRefreshToken = null,
    string ReplaceReason = "Token rotated",
    bool EnforceMfaChallenge = false,
    bool TrustIdpMfa = false,
    bool MfaSatisfied = false,
    string TwoFactorSource = "login",
    Guid? ImpersonatorAdminId = null,
    DateTimeOffset? IssuedAtUtc = null,
    bool CheckPasswordExpiry = false,
    bool EnforceConcurrentSessionLimit = true,
    bool CommitUnitOfWork = true,
    bool ForceMustChangePasswordFalse = false,
    bool RecordLoginActivity = false,
    Guid? PolicyTenantIdOverride = null,
    string DefaultRedirectPath = "/",
    string? LastWorkspaceKey = null,
    DateTime? AbsoluteExpiresAtOverride = null
);
