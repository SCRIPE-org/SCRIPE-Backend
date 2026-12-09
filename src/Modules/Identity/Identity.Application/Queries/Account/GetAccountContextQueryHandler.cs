using System.Security.Cryptography;
using System.Text.Json;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Admin;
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
    private readonly IAdminRepository _adminRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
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
        IAdminRepository adminRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IAdminPasskeyRepository passkeyRepository,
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
        _adminRepository = adminRepository;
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
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (admin is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var mapped = _mapper.Map<AdminResponse>(admin);
        var sessions = (await _refreshTokenRepository.GetActiveByAdminIdAsync(adminId, ct)) ?? [];
        var passkeys = (await _passkeyRepository.GetByAdminIdAsync(adminId, ct)) ?? [];
        var secProfile = await _sovereignRepository.GetSecurityProfileReadOnlyAsync(adminId, ct);
        var pref = await _sovereignRepository.GetPreferenceReadOnlyAsync(adminId, ct);

        int? backupCodesRemaining = null;
        if (admin.IsTwoFactorEnabled && !string.IsNullOrEmpty(admin.BackupCodesJson))
        {
            try
            {
                var codes = JsonSerializer.Deserialize<List<string>>(admin.BackupCodesJson);
                backupCodesRemaining = codes?.Count ?? 0;
            }
            catch (JsonException)
            {
                backupCodesRemaining = 0;
            }
        }

        var passwordPolicy = _securityPolicyService is not null
            ? await _securityPolicyService.GetPasswordPolicyAsync(admin.TenantId, ct)
            : null;
        var effectiveExpiryDays = passwordPolicy?.ExpiryDays;
        if (effectiveExpiryDays is > 0 && admin.PasswordLastChanged.HasValue)
        {
            var elapsedDays = (DateTime.UtcNow - admin.PasswordLastChanged.Value).TotalDays;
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
            admin,
            passkeys.Count,
            backupCodesRemaining,
            effectiveExpiryDays
        );
        var tierLabel =
            score >= 90 ? "Zero-Trust Sovereign"
            : score >= 75 ? "Hardened Enterprise"
            : "Standard Protected";
        var sudoStatus = await _sudoService.GetStatusAsync(adminId, ct);

        AccountPrincipalContextDto principalContext;
        if (_principalResolver is not null)
        {
            principalContext = await _principalResolver.ResolveAsync(admin, ct);
        }
        else if (_idEncryption is not null)
        {
            principalContext = await new AccountPrincipalContextResolver(
                _sovereignRepository,
                _idEncryption,
                _currentUser,
                _branchReader,
                _scopeAccessResolver
            ).ResolveAsync(admin, ct);
        }
        else
        {
            var isPlatform = !admin.TenantId.HasValue || admin.TenantId.Value == Guid.Empty;
            principalContext = new AccountPrincipalContextDto(
                PrincipalKind: isPlatform ? "PlatformAdmin" : "TenantUser",
                IsSuperAdmin: admin.IsSuperAdmin || admin.IsProtected,
                ControlPlaneLabel: isPlatform
                    ? "Platform Sovereign"
                    : (admin.Tenant?.Name ?? admin.ClubAffiliation ?? "Tenant Workspace"),
                ActiveTenantId: null,
                ActiveTenantName: isPlatform ? null : admin.Tenant?.Name,
                ActiveBranchId: null,
                ActiveBranchName: null,
                IsSolePrimaryOwner: false,
                HasStandingRootAuthority: isPlatform && (admin.IsSuperAdmin || admin.IsProtected),
                AvailableBranches: Array.Empty<AccountBranchOptionDto>()
            );
        }

        var isPlatformAdmin = string.Equals(
            principalContext.PrincipalKind,
            "PlatformAdmin",
            StringComparison.Ordinal
        );

        string? supportPin = null;
        if (!isPlatformAdmin)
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
        if (!isPlatformAdmin && admin.TenantId.HasValue && _subscriptionStatusProvider is not null)
        {
            var subStatus = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                admin.TenantId.Value,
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
            admin.IsTwoFactorEnabled,
            editionName,
            principalContext.ActiveBranchName,
            admin.IsAvailableForOperations,
            supportPin
        );

        var enrichedAdmin = mapped with
        {
            BackupCodesRemaining = backupCodesRemaining,
            SecurityScore = score,
            EditionName = editionName,
            ActiveBranchName = principalContext.ActiveBranchName,
            ClubAffiliation = isPlatformAdmin ? null : principalContext.ActiveTenantName,
        };

        var featureFlags = await AccountFeatureGateEvaluator.ResolveAccountFeatureFlagsAsync(
            isPlatformAdmin,
            admin.TenantId,
            _featureChecker,
            ct
        );

        return new AccountContextDto(
            enrichedAdmin,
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
        Identity.Domain.Entities.Admin admin,
        int passkeysCount,
        int? backupCodesRemaining,
        int? passwordExpiryDays = null
    )
    {
        var score = 30;
        if (admin.IsTwoFactorEnabled)
            score += 30;
        if (passkeysCount > 0)
            score += 25;
        if ((backupCodesRemaining ?? 0) >= 4)
            score += 10;
        var effectiveWindowDays = passwordExpiryDays is > 0 ? passwordExpiryDays.Value : 90;
        if (
            admin.PasswordLastChanged.HasValue
            && (DateTime.UtcNow - admin.PasswordLastChanged.Value).TotalDays <= effectiveWindowDays
        )
        {
            score += 5;
        }
        return Math.Clamp(score, 35, 100);
    }
}
