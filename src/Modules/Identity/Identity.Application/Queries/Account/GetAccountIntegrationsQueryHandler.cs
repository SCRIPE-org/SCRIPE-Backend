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
    private readonly IAdminRepository? _adminRepository;
    private readonly IPermissionRepository? _permissionRepository;
    private readonly ITenantPermissionRepository? _tenantPermissionRepository;
    private readonly IAuditLogRepository? _auditLogRepository;
    private readonly IConfiguration? _configuration;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IQuotaCounterService? _quotaCounterService;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountIntegrationsQueryHandler"/>.
    /// </summary>
    public GetAccountIntegrationsQueryHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IAdminRepository? adminRepository = null,
        IPermissionRepository? permissionRepository = null,
        ITenantPermissionRepository? tenantPermissionRepository = null,
        IAuditLogRepository? auditLogRepository = null,
        IConfiguration? configuration = null,
        IFeatureChecker? featureChecker = null,
        IQuotaCounterService? quotaCounterService = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _idEncryption = idEncryption;
        _l = localizer;
        _adminRepository = adminRepository;
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _auditLogRepository = auditLogRepository;
        _configuration = configuration;
        _featureChecker = featureChecker;
        _quotaCounterService = quotaCounterService;
    }

    /// <summary>
    /// Loads connected enterprise SSO providers, active Personal Access Tokens, and real rate-limit telemetry
    /// for the current administrator.
    /// </summary>
    public async Task<Result<AccountIntegrationsDto>> Handle(
        GetAccountIntegrationsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var admin = _adminRepository is not null
            ? await _adminRepository.GetWithRolesAsync(adminId, ct)
            : null;
        var tenantId = admin?.TenantId ?? _currentUser.TenantId;

        var ssoLinks =
            (
                await _sovereignRepository.GetIdentityProvidersWithLinksAsync(
                    adminId,
                    tenantId,
                    ct
                )
            ) ?? [];
        var pats = (await _sovereignRepository.GetPersonalAccessTokensAsync(adminId, ct)) ?? [];

        var (telemetry, patDailyCounts) = await BuildTelemetryAsync(adminId, pats, ct);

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
            admin,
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
                else if (
                    p.LastUsedAtUtc.HasValue
                    && p.LastUsedAtUtc.Value >= twentyFourHoursAgo
                )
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

        var isPlatformAdmin = capability.IsPlatformAdmin;
        var integrationsFeatureEnabled =
            isPlatformAdmin
            || await AccountFeatureGateEvaluator.IsIntegrationsApiKeysEnabledAsync(
                _featureChecker,
                tenantId,
                ct
            );

        var nowUtc = DateTime.UtcNow;
        var activePatCount = pats.Count(p =>
            !p.IsDeleted && p.RevokedAtUtc is null && p.ExpiresAtUtc > nowUtc
        );
        var patQuota = await ResolvePatQuotaAsync(
            isPlatformAdmin,
            integrationsFeatureEnabled,
            tenantId,
            activePatCount,
            ct
        );

        var availableScopes = integrationsFeatureEnabled
            ? capability.ScopeCatalog.Select(static s => s.Code).ToList()
            : [];
        var scopeCatalog = integrationsFeatureEnabled
            ? capability.ScopeCatalog
            : Array.Empty<AccountPatScopeOptionDto>();
        var principalKind = isPlatformAdmin ? "PlatformAdmin" : "TenantUser";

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

    private async Task<AccountPatQuotaDto> ResolvePatQuotaAsync(
        bool isPlatformAdmin,
        bool integrationsFeatureEnabled,
        Guid? tenantId,
        int activePatCount,
        CancellationToken ct
    )
    {
        if (isPlatformAdmin)
        {
            return new AccountPatQuotaDto(
                activePatCount,
                -1,
                IsUnlimited: true,
                Remaining: null,
                IsEnabled: true
            );
        }

        if (!integrationsFeatureEnabled)
        {
            return new AccountPatQuotaDto(
                activePatCount,
                0,
                IsUnlimited: false,
                Remaining: 0,
                IsEnabled: false
            );
        }

        if (tenantId is not Guid tid || tid == Guid.Empty || _featureChecker is null)
        {
            return new AccountPatQuotaDto(
                activePatCount,
                -1,
                IsUnlimited: true,
                Remaining: null,
                IsEnabled: true
            );
        }

        var maxLimit = await _featureChecker.GetLimitAsync(
            tid,
            "Integrations.ApiKeys.MaxPerTenant",
            ct
        );
        var effectiveActiveCount = activePatCount;
        if (_quotaCounterService is not null)
        {
            var snap = await _quotaCounterService.GetQuotaStatusAsync(
                tid,
                QuotaResourceTypes.ApiKey,
                ct
            );
            if (snap is not null && snap.IsEnforced)
            {
                effectiveActiveCount = Math.Max(activePatCount, snap.Used + snap.Reserved);
                if (maxLimit < 0 && snap.MaxLimit >= 0)
                    maxLimit = snap.MaxLimit;
            }
        }

        var isUnlimited = maxLimit < 0;
        int? remaining = isUnlimited ? null : Math.Max(0, maxLimit - effectiveActiveCount);
        return new AccountPatQuotaDto(
            effectiveActiveCount,
            maxLimit,
            isUnlimited,
            remaining,
            IsEnabled: true
        );
    }
}
