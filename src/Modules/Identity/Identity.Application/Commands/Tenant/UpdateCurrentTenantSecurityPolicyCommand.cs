using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;
using Identity.Domain.Enums;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Updates authentication, password, MFA, lockout, and operational security policies
/// for the caller's active tenant.
/// Strictly requires <c>tenant_security_policy.update</c>, Sudo step-up elevation, and
/// optimistic concurrency via <see cref="RowVersion"/>.
/// </summary>
public sealed record UpdateCurrentTenantSecurityPolicyCommand(
    int? PasswordMinLength = null,
    bool? PasswordRequireUppercase = null,
    bool? PasswordRequireNumber = null,
    bool? PasswordRequireSpecial = null,
    bool? PasswordRequireLowercase = null,
    int? PasswordHistoryCount = null,
    int? PasswordExpiryDays = null,
    bool? CheckBreachedPasswords = null,
    int? LoginLockoutThreshold = null,
    int? LoginLockoutMinutes = null,
    bool? Require2FA = null,
    string? IdentityProviderMode = null,
    TenantAuthenticationMode? AuthenticationMode = null,
    bool? AllowOwnerBreakGlassLocalLogin = null,
    VenueOperatorScopeMode? VenueOperatorScopeMode = null,
    byte[]? RowVersion = null,
    string? StepUpToken = null
) : ICommand, IRequireFeature, IInvalidatesCache, IIdempotentCommand, ISovereignSudoProtectedCommand
{
    /// <summary>Feature key gating tenant settings/security policy configuration.</summary>
    public string RequiredFeatureName => "Tenancy.Settings.Enabled";

    /// <summary>Unconditionally enforces strict Sudo elevation for tenant security policy mutations.</summary>
    public bool EnforceStrictStepUp => true;

    /// <summary>Idempotency key for deduplicating duplicate mutations.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Cache prefixes invalidated when tenant security policy changes.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Tenant:", "TenantSettings:", "SecurityPolicy:", "IdentityProviders:"];
}
