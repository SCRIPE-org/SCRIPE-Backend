using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cryptographic, session-bound, non-downgrading Sudo step-up elevation service.
/// Issues HMAC-SHA256 signed tickets stored in distributed cache and strictly bound to
/// (AdminId, SessionIdHash, MethodUsed) with mandatory anti-downgrade factor evaluation
/// and distributed brute-force lockout protection.
/// </summary>
public sealed partial class SudoService : ISudoService
{
    /// <summary>Default Sudo elevation TTL (15 minutes / 900 seconds).</summary>
    public static readonly TimeSpan ElevationTtl = TimeSpan.FromMinutes(15);

    private const int ElevationTtlSeconds = 900;
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);

    private const string PolicyPasskeyRequired = "PasskeyRequired";
    private const string PolicyTwoFactorRequired = "TwoFactorRequired";
    private const string PolicyStandard = "StandardPasswordOrMfa";

    private const string TicketCachePrefix = "sudo:ticket:";
    private const string SessionCachePrefix = "sudo:session:";
    private const string FailureCounterPrefix = "sudo:fail:";
    private const string LockoutPrefix = "sudo:lockout:";
    private const string SudoHeaderName = "X-Sudo-Token";
    private const string SudoCookieName = "scripe_sudo_token";

    private readonly IDistributedCache _distributedCache;
    private readonly IAdminRepository _adminRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IWebAuthnChallengeRepository _challengeRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITfaService _tfaService;
    private readonly IWebAuthnService _webAuthnService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditService _auditService;
    private readonly byte[] _signingKey;
    private readonly ILogger<SudoService> _logger;
    private readonly IHttpContextAccessor? _httpContextAccessor;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IDistributedLock? _distributedLock;
    private readonly ILocalizer? _l;
    private readonly IAccountRevocationCache? _accountRevocationCache;
    private readonly TimeSpan _challengeTtl;
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> FailureLockByAdmin = new();

    /// <summary>
    /// Initializes a new instance of <see cref="SudoService"/> class.
    /// </summary>
    public SudoService(
        IDistributedCache distributedCache,
        IAdminRepository adminRepository,
        IAdminPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        ITenantRepository tenantRepository,
        IPasswordHasher passwordHasher,
        ITfaService tfaService,
        IWebAuthnService webAuthnService,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IAuditService auditService,
        IOptions<JwtOptions> jwtOptions,
        ILogger<SudoService> logger,
        IHttpContextAccessor? httpContextAccessor = null,
        IConfiguration? configuration = null,
        ISecurityPolicyService? securityPolicyService = null,
        IDistributedLock? distributedLock = null,
        ILocalizer? localizer = null,
        IOptions<WebAuthnOptions>? webAuthnOptions = null,
        IAccountRevocationCache? accountRevocationCache = null
    )
    {
        _distributedCache = distributedCache;
        _adminRepository = adminRepository;
        _passkeyRepository = passkeyRepository;
        _challengeRepository = challengeRepository;
        _tenantRepository = tenantRepository;
        _passwordHasher = passwordHasher;
        _tfaService = tfaService;
        _webAuthnService = webAuthnService;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _auditService = auditService;
        _logger = logger;
        _httpContextAccessor = httpContextAccessor;
        _securityPolicyService = securityPolicyService;
        _distributedLock = distributedLock;
        _l = localizer;
        _accountRevocationCache = accountRevocationCache;
        var configuredTtl = webAuthnOptions?.Value?.ChallengeTtlSeconds ?? 0;
        _challengeTtl =
            configuredTtl > 0
                ? TimeSpan.FromSeconds(configuredTtl)
                : (
                    webAuthnService.ChallengeTtl > TimeSpan.Zero
                        ? webAuthnService.ChallengeTtl
                        : TimeSpan.FromMinutes(5)
                );

        var rawSecret = configuration?["Security:SudoSigningKey"] ?? jwtOptions.Value.Secret;

        if (string.IsNullOrWhiteSpace(rawSecret))
        {
            throw new InvalidOperationException(
                "Security:SudoSigningKey or Jwt:Secret must be configured for Sudo ticket signing."
            );
        }

        _signingKey = SHA256.HashData(
            Encoding.UTF8.GetBytes($"SCRIPE:SudoTicket:v1:{rawSecret.Trim()}")
        );
    }

    /// <inheritdoc />
    public async Task<SudoStatusDto> GetStatusAsync(Guid adminId, CancellationToken ct = default)
    {
        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (IsAdminUnavailableForSudo(admin))
        {
            return new SudoStatusDto(
                IsActive: false,
                ExpiresAtUtc: null,
                MethodUsed: null,
                AvailableMethods: Array.Empty<string>(),
                MandatoryFactorPolicy: PolicyTwoFactorRequired,
                RemainingSeconds: null,
                AllowsPasswordFallback: false
            );
        }

        var policyEval = await EvaluateFactorPolicyAsync(admin!, ct);
        var rawSessionId = ResolveCurrentSessionId();
        var sessionHash = string.IsNullOrEmpty(rawSessionId)
            ? null
            : ComputeSha256Hex(rawSessionId);
        if (string.IsNullOrEmpty(sessionHash))
        {
            return new SudoStatusDto(
                IsActive: false,
                ExpiresAtUtc: null,
                MethodUsed: null,
                AvailableMethods: policyEval.AvailableMethods,
                MandatoryFactorPolicy: policyEval.MandatoryFactorPolicy,
                RemainingSeconds: null,
                AllowsPasswordFallback: policyEval.AllowsPasswordFallback
            );
        }

        var activeRecord = await GetActiveSessionRecordAsync(adminId, sessionHash, ct);
        if (
            activeRecord is null
            || activeRecord.AdminId != adminId
            || !string.Equals(activeRecord.SessionHash, sessionHash, StringComparison.Ordinal)
            || activeRecord.ExpiresAtUtc <= DateTime.UtcNow
            || await IsSessionOrAccountRevokedAsync(
                adminId,
                rawSessionId!,
                activeRecord.IssuedAtUtc,
                ct
            )
        )
        {
            return new SudoStatusDto(
                IsActive: false,
                ExpiresAtUtc: null,
                MethodUsed: null,
                AvailableMethods: policyEval.AvailableMethods,
                MandatoryFactorPolicy: policyEval.MandatoryFactorPolicy,
                RemainingSeconds: null,
                AllowsPasswordFallback: policyEval.AllowsPasswordFallback
            );
        }

        var remainingSeconds = Math.Max(
            0,
            (int)Math.Floor((activeRecord.ExpiresAtUtc - DateTime.UtcNow).TotalSeconds)
        );

        return new SudoStatusDto(
            IsActive: remainingSeconds > 0,
            ExpiresAtUtc: activeRecord.ExpiresAtUtc,
            MethodUsed: activeRecord.MethodUsed,
            AvailableMethods: policyEval.AvailableMethods,
            MandatoryFactorPolicy: policyEval.MandatoryFactorPolicy,
            RemainingSeconds: remainingSeconds,
            AllowsPasswordFallback: policyEval.AllowsPasswordFallback
        );
    }

    /// <inheritdoc />
    public async Task<Result<SudoLockResponseDto>> LockAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var sessionHash = ResolveCurrentSessionHash();
        if (!string.IsNullOrEmpty(sessionHash))
        {
            var sessionKey = BuildSessionKey(adminId, sessionHash);
            var existingJti = await _distributedCache.GetStringAsync(sessionKey, ct);
            await _distributedCache.RemoveAsync(sessionKey, ct);

            if (!string.IsNullOrWhiteSpace(existingJti))
            {
                await _distributedCache.RemoveAsync(BuildTicketKey(existingJti), ct);
            }
        }

        await _auditService.LogSecurityEventAsync(
            "SudoLocked",
            $"AdminId={adminId}; SessionBound=true",
            ct
        );

        return new SudoLockResponseDto(Locked: true, LockedAtUtc: DateTime.UtcNow);
    }

    /// <inheritdoc />
    public async Task<Result> CanRemovePasskeyAsync(
        Guid adminId,
        Guid passkeyIdToRemove,
        CancellationToken ct = default
    )
    {
        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (admin is null || admin.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                IdentityLocalizationFallback.NotFound(_l, "admin", "Administrator not found.")
            );
        }

        var passkeys = await _passkeyRepository.GetByAdminIdAsync(adminId, ct);
        var remainingPasskeys = passkeys.Count(p => !p.IsDeleted && p.Id != passkeyIdToRemove);
        if (remainingPasskeys > 0)
        {
            return Result.Success();
        }

        var tenantRequires2Fa = await GetTenantRequires2FaAsync(admin.TenantId, ct);
        var hasTotp = admin.IsTwoFactorEnabled && !string.IsNullOrWhiteSpace(admin.TwoFactorSecret);
        var hasPassword = !string.IsNullOrWhiteSpace(admin.PasswordHash);

        if ((tenantRequires2Fa || !hasPassword) && !hasTotp)
        {
            return Error.Validation(
                "Identity.LastCredentialLocked",
                L(
                    "sudo.lastCredentialLocked",
                    "Cannot remove the sole enrolled passkey while multi-factor authentication is mandated or no password fallback protects your account."
                )
            );
        }

        return Result.Success();
    }

    private string L(string key, string fallback) =>
        IdentityLocalizationFallback.Get(_l, key, fallback);

    private string L(string key, object args, string fallback) =>
        IdentityLocalizationFallback.Get(_l, key, args, fallback);

    private static SudoValidationOutcome InvalidSudoOutcome(string code, string message) =>
        new(
            IsValid: false,
            FailureCode: code,
            FailureMessage: message,
            MethodUsed: null,
            ExpiresAtUtc: null
        );
}
