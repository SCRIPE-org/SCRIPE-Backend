using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Features;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Authoritative security policy resolution service reconciling recursive <see cref="TenantSettings"/>
/// inheritance (max depth 10 with cycle guard), edition entitlements via <see cref="IFeatureChecker"/>,
/// and runtime verification/JWT/security defaults.
/// </summary>
public sealed partial class SecurityPolicyService : ISecurityPolicyService
{
    private const int MaxInheritanceDepth = 10;
    private const int DefaultMinLength = 8;
    private const int AbsoluteMaxLength = 128;
    private const int DefaultHistoryCount = 5;
    private const int MaxHistoryCount = 24;
    private const int DefaultSessionTimeoutMinutes = 60;

    private readonly ITenantRepository _tenantRepository;
    private readonly IFeatureChecker _featureChecker;
    private readonly SecurityOptions _securityOptions;
    private readonly JwtOptions _jwtOptions;
    private readonly VerificationSettings _verificationSettings;
    private readonly ILogger<SecurityPolicyService> _logger;
    private readonly IRlsElevationScope? _rlsElevation;
    private readonly ICacheService? _cacheService;

    /// <summary>
    /// Initializes a new instance of <see cref="SecurityPolicyService"/>.
    /// </summary>
    public SecurityPolicyService(
        ITenantRepository tenantRepository,
        IFeatureChecker featureChecker,
        IOptions<SecurityOptions> securityOptions,
        IOptions<JwtOptions> jwtOptions,
        IOptions<VerificationSettings> verificationSettings,
        ILogger<SecurityPolicyService> logger,
        IRlsElevationScope? rlsElevation = null,
        ICacheService? cacheService = null
    )
    {
        _tenantRepository = tenantRepository;
        _featureChecker = featureChecker;
        _securityOptions = securityOptions.Value;
        _jwtOptions = jwtOptions.Value;
        _verificationSettings = verificationSettings.Value;
        _logger = logger;
        _rlsElevation = rlsElevation;
        _cacheService = cacheService;
    }

    /// <inheritdoc />
    public async Task<EffectiveSecurityPolicyDto> GetEffectivePolicyAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var settings = await LoadEffectiveSecuritySettingsSnapshotAsync(tenantId, ct);

        var minLength =
            settings.HasSettings && settings.PasswordMinLength > 0
                ? settings.PasswordMinLength
                : DefaultMinLength;
        minLength = Math.Clamp(minLength, 8, AbsoluteMaxLength);

        var historyCount = settings.HasSettings
            ? Math.Clamp(settings.PasswordHistoryCount, 0, MaxHistoryCount)
            : DefaultHistoryCount;

        int? expiryDays =
            settings.HasSettings && settings.PasswordExpiryDays is > 0
                ? settings.PasswordExpiryDays
                : null;

        var lockoutAttempts =
            settings.HasSettings && settings.LoginLockoutThreshold > 0
                ? settings.LoginLockoutThreshold
                : Math.Max(1, _securityOptions.MaxFailedAttempts);

        var lockoutMinutes =
            settings.HasSettings && settings.LoginLockoutMinutes > 0
                ? settings.LoginLockoutMinutes
                : Math.Max(1, _securityOptions.LockoutMinutes);

        var require2Fa = settings.HasSettings && settings.Require2FA;

        var sessionTimeoutMinutes = DefaultSessionTimeoutMinutes;
        int? maxConcurrentSessions = null;

        if (tenantId.HasValue)
        {
            var featureMinLength = await _featureChecker.GetLimitAsync(
                tenantId.Value,
                "Identity.PasswordPolicy.MinLength",
                ct
            );
            if (featureMinLength > 0)
            {
                minLength = Math.Clamp(Math.Max(minLength, featureMinLength), 8, AbsoluteMaxLength);
            }

            var featureMaxAttempts = await _featureChecker.GetLimitAsync(
                tenantId.Value,
                "Identity.Login.MaxAttempts",
                ct
            );
            if (featureMaxAttempts > 0)
            {
                lockoutAttempts = Math.Min(lockoutAttempts, featureMaxAttempts);
            }

            if (_featureChecker is not NoOpFeatureChecker)
            {
                if (require2Fa)
                {
                    var twoFaFeatureEnabled = await _featureChecker.IsEnabledAsync(
                        tenantId.Value,
                        "Identity.2FA.Enabled",
                        ct
                    );
                    if (!twoFaFeatureEnabled)
                    {
                        _logger.LogWarning(
                            "Tenant {TenantId} has persisted Require2FA=true while Identity.2FA.Enabled is disabled; evaluating Require2FA as false.",
                            tenantId.Value
                        );
                        require2Fa = false;
                    }
                }

                var featureRequire2Fa = await _featureChecker.IsEnabledAsync(
                    tenantId.Value,
                    "Identity.Require2FA",
                    ct
                );
                require2Fa = require2Fa || featureRequire2Fa;
            }

            var featureSessionTimeout = await _featureChecker.GetLimitAsync(
                tenantId.Value,
                "Identity.Session.TimeoutMinutes",
                ct
            );
            if (featureSessionTimeout > 0)
            {
                sessionTimeoutMinutes = featureSessionTimeout;
            }

            var featureMaxConcurrent = await _featureChecker.GetLimitAsync(
                tenantId.Value,
                "Identity.Session.MaxConcurrent",
                ct
            );
            if (featureMaxConcurrent > 0)
            {
                maxConcurrentSessions = featureMaxConcurrent;
            }
        }

        var passwordPolicy = new PasswordPolicyDto(
            MinLength: minLength,
            MaxLength: AbsoluteMaxLength,
            RequireUppercase: !settings.HasSettings || settings.PasswordRequireUppercase,
            RequireLowercase: settings.HasSettings && settings.PasswordRequireLowercase,
            RequireDigit: !settings.HasSettings || settings.PasswordRequireNumber,
            RequireSpecial: settings.HasSettings && settings.PasswordRequireSpecial,
            ExpiryDays: expiryDays,
            HistoryCount: historyCount,
            CheckBreachedPasswords: !settings.HasSettings || settings.CheckBreachedPasswords
        );

        var lockoutPolicy = new LockoutPolicyDto(
            MaxAttempts: lockoutAttempts,
            LockoutMinutes: lockoutMinutes
        );

        var mfaPolicy = new MfaPolicyDto(Require2FA: require2Fa);

        var sessionPolicy = new SessionPolicyDto(
            AccessTokenExpiryMinutes: Math.Max(1, _jwtOptions.ExpiryMinutes),
            RefreshTokenExpiryDays: Math.Max(1, _jwtOptions.RefreshExpiryDays),
            SessionTimeoutMinutes: sessionTimeoutMinutes,
            MaxConcurrentSessions: maxConcurrentSessions
        );

        var verificationPolicy = new VerificationPolicyDto(
            OtpExpirationMinutes: Math.Max(1, _verificationSettings.ExpirationMinutes),
            PasswordResetExpirationMinutes: Math.Max(
                1,
                _verificationSettings.PasswordResetExpirationMinutes
            ),
            MaxResendAttempts: Math.Max(1, _verificationSettings.MaxResendAttempts),
            ResendCooldownMinutes: Math.Max(1, _verificationSettings.ResendCooldownMinutes),
            MaxVerificationAttempts: Math.Max(1, _verificationSettings.MaxVerificationAttempts),
            ResendWindowMinutes: Math.Max(1, _verificationSettings.ResendWindowMinutes)
        );

        return new EffectiveSecurityPolicyDto(
            TenantId: tenantId,
            Password: passwordPolicy,
            Lockout: lockoutPolicy,
            Mfa: mfaPolicy,
            Session: sessionPolicy,
            Verification: verificationPolicy
        );
    }

    /// <inheritdoc />
    public async Task<PasswordPolicyDto> GetPasswordPolicyAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var policy = await GetEffectivePolicyAsync(tenantId, ct);
        return policy.Password;
    }

    /// <inheritdoc />
    public async Task<TenantSettings?> GetEffectiveTenantSettingsAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (!tenantId.HasValue)
        {
            return null;
        }

        var visited = new HashSet<Guid>();
        var currentId = tenantId;

        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.IdentityResolution,
            "SecurityPolicyService.GetEffectiveTenantSettingsAsync"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.IdentityResolution,
                "SecurityPolicyService.GetEffectiveTenantSettingsAsync"
            );

        for (var depth = 0; depth < MaxInheritanceDepth && currentId.HasValue; depth++)
        {
            if (!visited.Add(currentId.Value))
            {
                _logger.LogWarning(
                    "Detected cycle in TenantSettings parent hierarchy at tenant {TenantId} (depth {Depth})",
                    currentId.Value,
                    depth
                );
                return null;
            }

            var tenant = await _tenantRepository.GetByIdWithSettingsReadOnlyAsync(
                currentId.Value,
                ct
            );
            if (tenant is null)
            {
                return null;
            }

            if (tenant.Settings is not null)
            {
                return tenant.Settings;
            }

            currentId = tenant.ParentTenantId;
        }

        if (currentId.HasValue)
        {
            _logger.LogWarning(
                "TenantSettings hierarchy exceeded max inheritance depth {MaxDepth} starting at tenant {TenantId}",
                MaxInheritanceDepth,
                tenantId.Value
            );
        }

        return null;
    }
}
