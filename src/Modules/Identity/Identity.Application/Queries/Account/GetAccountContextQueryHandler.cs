using System.Security.Cryptography;
using System.Text.Json;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.User;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountContextQuery"/>.
/// </summary>
public sealed class GetAccountContextQueryHandler
    : IRequestHandler<GetAccountContextQuery, Result<AccountContextDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IUserPasskeyRepository _passkeyRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ISudoService _sudoService;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IAccountPrincipalContextResolver? _principalResolver;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ISubscriptionStatusProvider? _subscriptionStatusProvider;
    private readonly IFeatureChecker? _featureChecker;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly IBranchOperationsReader? _branchReader;
    private readonly IOperationalScopeAccessResolver? _scopeAccessResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountContextQueryHandler"/>.
    /// </summary>
    public GetAccountContextQueryHandler(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IUserPasskeyRepository passkeyRepository,
        ISovereignAccountRepository sovereignRepository,
        ISudoService sudoService,
        IMapper mapper,
        ILocalizer localizer,
        IAccountPrincipalContextResolver? principalResolver = null,
        IIdEncryptionService? idEncryption = null,
        ISubscriptionStatusProvider? subscriptionStatusProvider = null,
        IFeatureChecker? featureChecker = null,
        ISecurityPolicyService? securityPolicyService = null,
        IBranchOperationsReader? branchReader = null,
        IOperationalScopeAccessResolver? scopeAccessResolver = null
    )
    {
        _currentUser = currentUser;
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passkeyRepository = passkeyRepository;
        _sovereignRepository = sovereignRepository;
        _sudoService = sudoService;
        _mapper = mapper;
        _l = localizer;
        _principalResolver = principalResolver;
        _idEncryption = idEncryption;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _featureChecker = featureChecker;
        _securityPolicyService = securityPolicyService;
        _branchReader = branchReader;
        _scopeAccessResolver = scopeAccessResolver;
    }

    /// <summary>
    /// Returns aggregated account context, telemetry HUD, and regional workstation preferences without mutating persistence.
    /// </summary>
    public async Task<Result<AccountContextDto>> Handle(
        GetAccountContextQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid userId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var user = await _userRepository.GetWithRolesAsync(userId, ct);
        if (user is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var mapped = AccountPrincipalContextResolver.ApplySessionScope(
            _mapper.Map<UserResponse>(user),
            _currentUser
        );
        var sessions = (await _refreshTokenRepository.GetActiveByUserIdAsync(userId, ct)) ?? [];
        var passkeys = (await _passkeyRepository.GetByUserIdAsync(userId, ct)) ?? [];
        var secProfile = await _sovereignRepository.GetSecurityProfileReadOnlyAsync(userId, ct);
        var pref = await _sovereignRepository.GetPreferenceReadOnlyAsync(userId, ct);

        int? backupCodesRemaining = null;
        if (user.IsTwoFactorEnabled && !string.IsNullOrEmpty(user.BackupCodesJson))
        {
            try
            {
                var codes = JsonSerializer.Deserialize<List<string>>(user.BackupCodesJson);
                backupCodesRemaining = codes?.Count ?? 0;
            }
            catch (JsonException)
            {
                backupCodesRemaining = 0;
            }
        }

        var passwordPolicy = _securityPolicyService is not null
            ? await _securityPolicyService.GetPasswordPolicyAsync(user.TenantId, ct)
            : null;
        var effectiveExpiryDays = passwordPolicy?.ExpiryDays;
        if (effectiveExpiryDays is > 0 && user.PasswordLastChanged.HasValue)
        {
            var elapsedDays = (DateTime.UtcNow - user.PasswordLastChanged.Value).TotalDays;
            mapped = mapped with
            {
                IsPasswordExpired = elapsedDays > effectiveExpiryDays.Value,
                DaysUntilPasswordExpiry = Math.Max(0, effectiveExpiryDays.Value - (int)elapsedDays),
            };
        }
        else if (passwordPolicy is not null && effectiveExpiryDays is null or <= 0)
        {
            mapped = mapped with { IsPasswordExpired = false, DaysUntilPasswordExpiry = null };
        }

        var score = ComputeSecurityScore(
            user,
            passkeys.Count,
            backupCodesRemaining,
            effectiveExpiryDays
        );
        var tierLabel =
            score >= 90 ? "Zero-Trust Sovereign"
            : score >= 75 ? "Hardened Enterprise"
            : "Standard Protected";
        var sudoStatus = await _sudoService.GetStatusAsync(userId, ct);

        AccountPrincipalContextDto principalContext;
        if (_principalResolver is not null)
        {
            principalContext = await _principalResolver.ResolveAsync(user, ct);
        }
        else if (_idEncryption is not null)
        {
            principalContext = await new AccountPrincipalContextResolver(
                _sovereignRepository,
                _idEncryption,
                _currentUser,
                _branchReader,
                _scopeAccessResolver
            ).ResolveAsync(user, ct);
        }
        else
        {
            var isPlatform = !user.TenantId.HasValue || user.TenantId.Value == Guid.Empty;
            principalContext = new AccountPrincipalContextDto(
                PrincipalKind: isPlatform ? "PlatformUser" : "TenantUser",
                IsSuperUser: user.IsSuperUser && !AccountPrincipalContextResolver.IsScopedSession(_currentUser),
                ControlPlaneLabel: isPlatform
                    ? "Platform Sovereign"
                    : (user.Tenant?.Name ?? user.ClubAffiliation ?? "Tenant Workspace"),
                ActiveTenantId: null,
                ActiveTenantName: isPlatform ? null : user.Tenant?.Name,
                ActiveBranchId: null,
                ActiveBranchName: null,
                IsSolePrimaryOwner: false,
                HasStandingRootAuthority: isPlatform
                    && user.IsSuperUser
                    && !AccountPrincipalContextResolver.IsScopedSession(_currentUser),
                AvailableBranches: Array.Empty<AccountBranchOptionDto>()
            );
        }

        var isPlatformUser = string.Equals(
            principalContext.PrincipalKind,
            "PlatformUser",
            StringComparison.Ordinal
        );

        string? supportPin = null;
        if (!isPlatformUser)
        {
            var rawPin = secProfile?.SupportVerificationPin;
            if (
                !string.IsNullOrWhiteSpace(rawPin)
                && !string.Equals(rawPin, "842-910", StringComparison.Ordinal)
            )
            {
                supportPin = rawPin;
            }
            else
            {
                var pin = RandomNumberGenerator.GetInt32(100000, 1000000);
                supportPin = $"{pin / 1000:000}-{pin % 1000:000}";
            }
        }

        string? editionName = null;
        if (!isPlatformUser && user.TenantId.HasValue && _subscriptionStatusProvider is not null)
        {
            var subStatus = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                user.TenantId.Value,
                ct
            );
            editionName = subStatus?.EditionName;
        }

        var hud = new AccountTelemetryHudDto(
            score,
            tierLabel,
            sudoStatus.IsActive,
            sudoStatus.ExpiresAtUtc,
            sessions.Count,
            passkeys.Count,
            user.IsTwoFactorEnabled,
            editionName,
            principalContext.ActiveBranchName,
            user.IsAvailableForOperations,
            supportPin
        );

        var enrichedUser = mapped with
        {
            BackupCodesRemaining = backupCodesRemaining,
            SecurityScore = score,
            EditionName = editionName,
            ActiveBranchName = principalContext.ActiveBranchName,
            ClubAffiliation = isPlatformUser ? null : principalContext.ActiveTenantName,
        };

        var featureFlags = await AccountFeatureGateEvaluator.ResolveAccountFeatureFlagsAsync(
            isPlatformUser,
            user.TenantId,
            _featureChecker,
            ct
        );

        return new AccountContextDto(
            enrichedUser,
            hud,
            pref?.ThemeMode ?? "dark",
            pref?.AccentHue ?? "lime",
            pref?.InterfaceDensity ?? "comfortable",
            pref?.PrivacyBlurEnabled ?? false,
            pref?.LanguageCode ?? "en",
            pref?.OperatingTimezone ?? "Africa/Cairo",
            pref?.NumeralSystem ?? "latn",
            principalContext,
            featureFlags
        );
    }

    internal static int ComputeSecurityScore(
        Identity.Domain.Entities.User user,
        int passkeysCount,
        int? backupCodesRemaining,
        int? passwordExpiryDays = null
    )
    {
        var score = 30;
        if (user.IsTwoFactorEnabled)
            score += 30;
        if (passkeysCount > 0)
            score += 25;
        if ((backupCodesRemaining ?? 0) >= 4)
            score += 10;
        var effectiveWindowDays = passwordExpiryDays is > 0 ? passwordExpiryDays.Value : 90;
        if (
            user.PasswordLastChanged.HasValue
            && (DateTime.UtcNow - user.PasswordLastChanged.Value).TotalDays <= effectiveWindowDays
        )
        {
            score += 5;
        }
        return Math.Clamp(score, 35, 100);
    }
}
