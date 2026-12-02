namespace Identity.Application.Abstractions;

/// <summary>
/// Complete reconciled security policy for a tenant (or system fallback when <see cref="TenantId"/> is null),
/// combining recursive <c>TenantSettings</c> inheritance, edition entitlements, and platform options.
/// </summary>
public sealed record EffectiveSecurityPolicyDto(
    Guid? TenantId,
    PasswordPolicyDto Password,
    LockoutPolicyDto Lockout,
    MfaPolicyDto Mfa,
    SessionPolicyDto Session,
    VerificationPolicyDto Verification
);
