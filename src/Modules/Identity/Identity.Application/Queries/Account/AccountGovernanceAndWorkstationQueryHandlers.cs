// FILE-EXCEPTION: file length
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Handler for <see cref="GetAccountGovernanceQuery"/>.
/// Computes PBAC Effective Permission Matrix, Provenance Lineage (Edition -> Branch -> Role -> Delegation), and Delegations from database entities.
/// </summary>
public sealed class GetAccountGovernanceQueryHandler
    : IRequestHandler<GetAccountGovernanceQuery, Result<AccountGovernanceSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ICurrentUser _currentUser;

    public GetAccountGovernanceQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountGovernanceSliceDto>> Handle(
        GetAccountGovernanceQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (admin is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Administrator not found.");
        }

        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin.TenantId, ct);
        var delegations = await _sovereignRepository.GetDelegationsAsync(adminId, admin.TenantId, ct);
        var rolePersonas = await _sovereignRepository.GetTenantRolePersonasAsync(admin.TenantId, ct);

        var perms = _currentUser.Permissions.Any()
            ? _currentUser.Permissions.ToList()
            : rolePersonas.SelectMany(rp => rp.GrantedPermissions).Distinct().ToList();

        TenantSubscriptionInfo? subInfo = null;
        if (admin.TenantId.HasValue)
        {
            subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(admin.TenantId.Value, ct);
        }

        var editionName = subInfo?.EditionName ?? admin.Tenant?.EditionName ?? "Platform Sovereign";
        var primaryRole = admin.AdminRoles?.FirstOrDefault()?.Role?.NameEn ?? rolePersonas.FirstOrDefault()?.RoleTitle ?? "Administrator";
        var branchName = admin.Tenant?.Name ?? admin.Tenant?.Code ?? "Global Platform";
        var restrictedMap = _currentUser.RestrictedFields;
        var activeDelegationSource = delegations
            .FirstOrDefault(d => d.DelegateAdminId == adminId && d.RevokedAtUtc == null && d.ExpiresAtUtc > DateTime.UtcNow)
            ?.DelegateDisplayName;

        var lineage = perms.Take(32).Select(code =>
        {
            var domain = code.Contains('.') ? code.Split('.')[0].ToUpperInvariant() : "IDENTITY";
            var isRestricted = restrictedMap != null && restrictedMap.ContainsKey(domain.ToLowerInvariant());
            return new PermissionProvenanceNodeDto(
                code,
                domain,
                editionName,
                branchName,
                primaryRole,
                activeDelegationSource,
                isRestricted
            );
        }).ToList();

        var delegationItems = delegations.Select(d =>
        {
            var status = d.RevokedAtUtc != null
                ? "Revoked"
                : d.ExpiresAtUtc <= DateTime.UtcNow
                    ? "Expired"
                    : "Active";

            return new AdminDelegationItemDto(
                d.Id,
                d.PrincipalAdminId,
                d.DelegateAdminId,
                d.DelegateDisplayName,
                d.DelegationType,
                AccountSecurityScoreHelper.ParseStringList(d.GrantedScopesJson),
                d.Justification,
                d.StartsAtUtc,
                d.ExpiresAtUtc,
                d.RevokedAtUtc,
                status
            );
        }).ToList();

        var personas = rolePersonas
            .Select(rp => new GovernancePersonaOptionDto(
                rp.PersonaId,
                rp.RoleTitle,
                rp.ScopeSummary,
                rp.GrantedPermissions
            ))
            .ToList();

        return new AccountGovernanceSliceDto(
            perms,
            lineage,
            delegationItems,
            secProfile.SuccessionCustodianAdminId,
            secProfile.SuccessionCustodianAdminId?.ToString(),
            personas
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountActivityQuery"/>.
/// Builds a tamper-evident SHA-256 hash-chained personal audit ledger from database AuditLogs.
/// </summary>
public sealed class GetAccountActivityQueryHandler
    : IRequestHandler<GetAccountActivityQuery, Result<AccountActivitySliceDto>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountActivityQueryHandler(
        IAuditLogRepository auditLogRepository,
        ICurrentUser currentUser
    )
    {
        _auditLogRepository = auditLogRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountActivitySliceDto>> Handle(
        GetAccountActivityQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var count = Math.Clamp(request.Count, 1, 100);
        var logs = await _auditLogRepository.GetSecurityEventsForUserAsync(_currentUser.Id.Value, 1, count, ct);

        var entries = new List<SovereignAuditEntryDto>();
        var prevHash = "0000000000000000000000000000000000000000000000000000000000000000";

        foreach (var log in logs.OrderBy(l => l.Timestamp))
        {
            var payload = string.IsNullOrWhiteSpace(log.Metadata) ? "{}" : log.Metadata;
            var chainInput = $"{prevHash}|{log.Id}|{log.EventType}|{log.Timestamp:O}|{payload}";
            var chainHash = SovereignAccountSecurityEvaluator.HashSha256(chainInput);

            entries.Add(new SovereignAuditEntryDto(
                log.Id,
                log.EventType,
                log.IsSuccess ? "Information" : "Warning",
                log.Timestamp,
                log.IpAddress ?? string.Empty,
                log.CorrelationId ?? $"corr-{log.Id.ToString("N")[..8]}",
                prevHash[..16],
                chainHash[..32],
                payload
            ));

            prevHash = chainHash;
        }

        entries.Reverse();

        return new AccountActivitySliceDto(
            entries,
            entries.Count,
            true,
            prevHash[..32]
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountPrivacyQuery"/>.
/// </summary>
public sealed class GetAccountPrivacyQueryHandler
    : IRequestHandler<GetAccountPrivacyQuery, Result<AccountPrivacySliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountPrivacyQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountPrivacySliceDto>> Handle(
        GetAccountPrivacyQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin?.TenantId, ct);
        var fingerprint = $"SHA256:{SovereignAccountSecurityEvaluator.HashSha256(adminId.ToString())[..24].ToUpperInvariant()}";

        return new AccountPrivacySliceDto(
            secProfile.EncryptedVaultCiphertext,
            secProfile.AiTelemetryConsentEnabled,
            secProfile.ModifiedAt ?? secProfile.CreatedAt,
            fingerprint,
            "AES-256-GCM"
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountPreferencesQuery"/>.
/// </summary>
public sealed class GetAccountPreferencesQueryHandler
    : IRequestHandler<GetAccountPreferencesQuery, Result<AccountPreferencesSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountPreferencesQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountPreferencesSliceDto>> Handle(
        GetAccountPreferencesQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin?.TenantId, ct);

        return new AccountPreferencesSliceDto(
            pref.SchemaVersion,
            pref.ThemeMode,
            pref.AccentHue,
            pref.InterfaceDensity,
            pref.PrivacyBlurEnabled,
            pref.LaunchpadHotkeysJson,
            pref.SavedPresetsJson
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountAccessibilityQuery"/>.
/// </summary>
public sealed class GetAccountAccessibilityQueryHandler
    : IRequestHandler<GetAccountAccessibilityQuery, Result<AccountAccessibilitySliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountAccessibilityQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountAccessibilitySliceDto>> Handle(
        GetAccountAccessibilityQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin?.TenantId, ct);

        return new AccountAccessibilitySliceDto(
            pref.SunlightModeEnabled,
            pref.ColorBlindMode,
            pref.ReducedMotionEnabled,
            pref.AriaVerbosity,
            pref.TypographyScale,
            pref.LanguageCode,
            pref.OperatingTimezone,
            pref.NumeralSystem,
            pref.CalendarSystem,
            pref.FirstDayOfWeek,
            pref.TelemetryUnitSystem
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountAiCopilotQuery"/>.
/// </summary>
public sealed class GetAccountAiCopilotQueryHandler
    : IRequestHandler<GetAccountAiCopilotQuery, Result<AccountAiCopilotSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountAiCopilotQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountAiCopilotSliceDto>> Handle(
        GetAccountAiCopilotQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin?.TenantId, ct);
        var sec = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin?.TenantId, ct);

        var directives = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(pref.AiCopilotPersonaJson);
            if (doc.RootElement.TryGetProperty("directives", out var dirArr) && dirArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in dirArr.EnumerateArray())
                {
                    if (item.GetString() is { Length: > 0 } s)
                    {
                        directives.Add(s);
                    }
                }
            }
        }
        catch
        {
            // Ignore malformed JSON
        }

        return new AccountAiCopilotSliceDto(
            pref.AiCopilotPersonaJson,
            sec.AiTelemetryConsentEnabled,
            directives
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountNotificationsQuery"/>.
/// </summary>
public sealed class GetAccountNotificationsQueryHandler
    : IRequestHandler<GetAccountNotificationsQuery, Result<AccountNotificationsSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountNotificationsQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountNotificationsSliceDto>> Handle(
        GetAccountNotificationsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin?.TenantId, ct);

        return new AccountNotificationsSliceDto(pref.NotificationMatrixJson);
    }
}
