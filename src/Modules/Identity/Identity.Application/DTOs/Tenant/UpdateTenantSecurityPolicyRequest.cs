using Identity.Domain.Enums;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request payload for updating tenant authentication, password, MFA, lockout,
/// and operational scope security policies.
/// Separated from general branding/customization settings under SCRIPE-805 (F-SEC-001).
/// </summary>
public sealed record UpdateTenantSecurityPolicyRequest
{
    /// <summary>Minimum required password length (8 to 128).</summary>
    public int? PasswordMinLength { get; init; }

    /// <summary>Whether passwords must include an uppercase ASCII letter.</summary>
    public bool? PasswordRequireUppercase { get; init; }

    /// <summary>Whether passwords must include a numeric digit.</summary>
    public bool? PasswordRequireNumber { get; init; }

    /// <summary>Whether passwords must include a special character.</summary>
    public bool? PasswordRequireSpecial { get; init; }

    /// <summary>Whether passwords must include a lowercase ASCII letter.</summary>
    public bool? PasswordRequireLowercase { get; init; }

    /// <summary>Number of previous passwords remembered to prevent reuse (0 to 24).</summary>
    public int? PasswordHistoryCount { get; init; }

    /// <summary>Maximum password age in days before rotation is required (0 = never expires, up to 3650).</summary>
    public int? PasswordExpiryDays { get; init; }

    /// <summary>Whether passwords should be screened against known breach corpuses.</summary>
    public bool? CheckBreachedPasswords { get; init; }

    /// <summary>Failed login threshold before account lockout (3 to 20).</summary>
    public int? LoginLockoutThreshold { get; init; }

    /// <summary>Account lockout duration in minutes (1 to 1440).</summary>
    public int? LoginLockoutMinutes { get; init; }

    /// <summary>Whether two-factor authentication is mandatory for tenant administrators.</summary>
    public bool? Require2FA { get; init; }

    /// <summary>Identity provider mode ("inherit" or "custom").</summary>
    public string? IdentityProviderMode { get; init; }

    /// <summary>Tenant authentication enforcement mode (Hybrid or SsoOnly).</summary>
    public TenantAuthenticationMode? AuthenticationMode { get; init; }

    /// <summary>Whether tenant owner break-glass local login remains permitted under SsoOnly.</summary>
    public bool? AllowOwnerBreakGlassLocalLogin { get; init; }

    /// <summary>Operational branch/venue scope enforcement mode.</summary>
    public VenueOperatorScopeMode? VenueOperatorScopeMode { get; init; }

    /// <summary>Domain-neutral alias for <see cref="VenueOperatorScopeMode"/>.</summary>
    public VenueOperatorScopeMode? OperationalScopeMode { get; init; }

    /// <summary>Optimistic concurrency token verified against <c>TenantSettings.RowVersion</c>.</summary>
    public byte[]? RowVersion { get; init; }

    /// <summary>Cryptographic Sudo elevation ticket.</summary>
    public string? StepUpToken { get; init; }

    /// <summary>Resolves the effective operational scope mode across neutral and legacy aliases.</summary>
    public VenueOperatorScopeMode? ResolveOperationalScopeMode() =>
        OperationalScopeMode ?? VenueOperatorScopeMode;
}
