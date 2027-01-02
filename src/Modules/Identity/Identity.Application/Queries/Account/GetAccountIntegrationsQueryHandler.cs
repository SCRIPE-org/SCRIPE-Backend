using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Account;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountIntegrationsQuery"/>.
/// Loads real connected Enterprise SSO Providers, Personal Access Tokens, capability-derived PAT scopes,
/// and backend rate-limit / usage telemetry.
/// </summary>
public sealed partial class GetAccountIntegrationsQueryHandler
    : IRequestHandler<GetAccountIntegrationsQuery, Result<AccountIntegrationsDto>>
{
    private const int DefaultPerUserRateLimitPerMinute = 100;

    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IUserRepository? _userRepository;
    private readonly IPermissionRepository? _permissionRepository;
    private readonly ITenantPermissionRepository? _tenantPermissionRepository;
    private readonly IAuditLogRepository? _auditLogRepository;
    private readonly IConfiguration? _configuration;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IQuotaCounterService? _quotaCounterService;
    private readonly TenantCredentialUsage? _credentialUsage;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountIntegrationsQueryHandler"/>.
    /// </summary>
    public GetAccountIntegrationsQueryHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IUserRepository? userRepository = null,
        IPermissionRepository? permissionRepository = null,
        ITenantPermissionRepository? tenantPermissionRepository = null,
        IAuditLogRepository? auditLogRepository = null,
        IConfiguration? configuration = null,
        IFeatureChecker? featureChecker = null,
        IQuotaCounterService? quotaCounterService = null,
        TenantCredentialUsage? credentialUsage = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _idEncryption = idEncryption;
        _l = localizer;
        _userRepository = userRepository;
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _auditLogRepository = auditLogRepository;
        _configuration = configuration;
        _featureChecker = featureChecker;
        _quotaCounterService = quotaCounterService;
        _credentialUsage = credentialUsage;
    }

    /// <summary>
    /// Loads connected enterprise SSO providers, active Personal Access Tokens, and real rate-limit telemetry
    /// for the current operator.
    /// </summary>
    public async Task<Result<AccountIntegrationsDto>> Handle(
        GetAccountIntegrationsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid userId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var user = _userRepository is not null
            ? await _userRepository.GetWithRolesAsync(userId, ct)
            : null;
        var tenantId = user?.TenantId ?? _currentUser.TenantId;

        var ssoLinks = (
            await _sovereignRepository.GetIdentityProvidersWithLinksAsync(userId, tenantId, ct)
        ) ?? [];
        var pats = (await _sovereignRepository.GetPersonalAccessTokensAsync(userId, ct)) ?? [];

        var (telemetry, patDailyCounts) = await BuildTelemetryAsync(userId, pats, ct);

        var ssoDtos = ssoLinks
            .Select(s => new AccountSsoLinkDto(
                _idEncryption.Encrypt(s.ProviderId),
                s.DisplayName,
                s.ProtocolType,
                s.IsLinked,
                s.ExternalSubjectId,
                s.ExternalEmail,
                s.LinkedAtUtc
            ))
            .ToList();

        var capability = await AccountScopePolicyHelper.ResolveCallerCapabilitiesAsync(
            user,
            _currentUser,
            _permissionRepository,
            _tenantPermissionRepository,
            ct
        );

        capability = await AccountFeatureGateEvaluator.FilterCapabilitiesByFeaturesAsync(
            capability,
            tenantId,
            _featureChecker,
            ct
        );

        var catalogByCode = capability.ScopeCatalog.ToDictionary(
            static item => item.Code,
            StringComparer.OrdinalIgnoreCase
        );

        var twentyFourHoursAgo = DateTime.UtcNow.AddHours(-24);
        var patDtos = pats.Select(p =>
            {
                int? dailyCount = null;
                if (_auditLogRepository is not null)
                {
                    var auditedCount = patDailyCounts.GetValueOrDefault(p.Id);
                    var usedToday =
                        p.LastUsedAtUtc.HasValue && p.LastUsedAtUtc.Value >= twentyFourHoursAgo;
                    dailyCount = usedToday ? Math.Max(auditedCount, 1) : auditedCount;
                }
                else if (p.LastUsedAtUtc.HasValue && p.LastUsedAtUtc.Value >= twentyFourHoursAgo)
                {
                    dailyCount = 1;
                }

                var parsedScopes = AccountScopePolicyHelper.ParseStringListJson(p.ScopesJson);
                return new AccountPersonalAccessTokenDto(
                    _idEncryption.Encrypt(p.Id),
                    p.Name,
                    p.TokenPrefix,
                    parsedScopes,
                    p.CreatedAt,
                    p.ExpiresAtUtc,
                    p.LastUsedAtUtc,
                    p.LastUsedIp,
                    AccountScopePolicyHelper.ParseStringListJson(p.AllowedCidrsJson),
                    RateLimitPerMinute: telemetry.RequestsPerMinuteLimit,
                    DailyRequestCount: dailyCount,
                    Description: p.Description,
                    ScopeDetails: AccountScopePolicyHelper.ResolveScopeDetails(
                        parsedScopes,
                        catalogByCode
                    ),
                    RowVersion: p.RowVersion
                );
            })
            .ToList();

        var isPlatformUser = capability.IsPlatformUser;
        var integrationsFeatureEnabled =
            isPlatformUser
            || await AccountFeatureGateEvaluator.IsIntegrationsApiKeysEnabledAsync(
                _featureChecker,
                tenantId,
                ct
            );

        var nowUtc = DateTime.UtcNow;
        var recentActiveCount = pats.Count(p =>
            !p.IsDeleted && p.RevokedAtUtc is null && p.ExpiresAtUtc > nowUtc
        );
        var patQuota = await ResolvePatQuotaAsync(
            isPlatformUser,
            integrationsFeatureEnabled,
            tenantId,
            userId,
            nowUtc,
            recentActiveCount,
            ct
        );

        var availableScopes = integrationsFeatureEnabled
            ? capability.ScopeCatalog.Select(static s => s.Code).ToList()
            : [];
        var scopeCatalog = integrationsFeatureEnabled
            ? capability.ScopeCatalog
            : Array.Empty<AccountPatScopeOptionDto>();
        var principalKind = isPlatformUser ? "PlatformUser" : "TenantUser";

        return new AccountIntegrationsDto(
            ssoDtos,
            patDtos,
            availableScopes,
            scopeCatalog,
            principalKind,
            telemetry,
            integrationsFeatureEnabled,
            patQuota
        );
    }

    private async Task<AccountPatQuotaDto?> ResolvePatQuotaAsync(
        bool isPlatformUser,
        bool integrationsFeatureEnabled,
        Guid? tenantId,
        Guid userId,
        DateTime nowUtc,
        int activePatCount,
        CancellationToken ct
    )
    {
        if (isPlatformUser)
        {
            return new AccountPatQuotaDto(
                activePatCount,
                -1,
                IsUnlimited: true,
                Remaining: null,
                IsEnabled: true
            );
        }

        if (
            tenantId is not Guid tid
            || tid == Guid.Empty
            || _currentUser.TenantId != tid
            || AccountPrincipalContextResolver.IsScopedSession(_currentUser)
        )
            return null;

        var quota = integrationsFeatureEnabled
            ? await AccountCredentialQuota.ReadAsync(
                _currentUser,
                tid,
                _featureChecker,
                _credentialUsage,
                _quotaCounterService,
                nowUtc,
                ct
            )
            : null;
        if (integrationsFeatureEnabled && quota is null)
            return null;

        int personal;
        try
        {
            personal = await _sovereignRepository.CountActivePersonalAccessTokensAsync(
                userId,
                tid,
                nowUtc,
                ct
            );
        }
        catch (Exception ex) when (AccountCredentialQuota.IsReadFailure(ex))
        {
            ct.ThrowIfCancellationRequested();
            return null;
        }

        ct.ThrowIfCancellationRequested();
        if (personal < 0 || personal > quota?.Active)
            return null;

        return quota is null
            ? new AccountPatQuotaDto(personal, 0, IsUnlimited: false, Remaining: 0, IsEnabled: false)
            : new AccountPatQuotaDto(personal, quota.Limit, quota.Limit == -1, quota.Remaining, true);
    }
}
