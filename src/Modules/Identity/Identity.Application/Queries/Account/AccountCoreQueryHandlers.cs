// FILE-EXCEPTION: file length
using System.Text.Json;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Handler for <see cref="GetAccountContextQuery"/>.
/// Aggregates the administrator profile, Security Posture Ring score, Hardening Checklist, and Edition summary from database &amp; subscription providers.
/// </summary>
public sealed class GetAccountContextQueryHandler
    : IRequestHandler<GetAccountContextQuery, Result<AccountContextResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ISubscriptionPricingSummary _subscriptionPricingSummary;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    public GetAccountContextQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        IAdminPasskeyRepository passkeyRepository,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ISubscriptionPricingSummary subscriptionPricingSummary,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _passkeyRepository = passkeyRepository;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _subscriptionPricingSummary = subscriptionPricingSummary;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    public async Task<Result<AccountContextResponse>> Handle(
        GetAccountContextQuery request,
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

        var profileDto = _mapper.Map<AdminResponse>(admin);
        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin.TenantId, ct);
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin.TenantId, ct);
        var passkeys = await _passkeyRepository.GetByAdminIdAsync(adminId, ct);
        var credentials = await _sovereignRepository.GetCredentialsAsync(adminId, admin.TenantId, ct);
        var devices = await _sovereignRepository.GetDevicesAsync(adminId, admin.TenantId, ct);
        var delegations = await _sovereignRepository.GetDelegationsAsync(adminId, admin.TenantId, ct);

        var checklist = AccountSecurityScoreHelper.BuildChecklist(admin, secProfile, passkeys.Count, credentials.Count);
        var score = checklist.Where(c => c.Completed).Sum(c => c.Weight);

        profileDto = profileDto with { SecurityScore = score };

        TenantSubscriptionInfo? subInfo = null;
        TenantPricingSummaryDto? pricingInfo = null;
        if (admin.TenantId.HasValue)
        {
            subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(admin.TenantId.Value, ct);
            pricingInfo = await _subscriptionPricingSummary.GetForTenantAsync(admin.TenantId.Value, ct);
        }

        var editionName = subInfo?.EditionName ?? profileDto.EditionName ?? admin.Tenant?.EditionName ?? "Platform Sovereign";
        var editionTierKey = editionName.ToLowerInvariant().Replace(' ', '-');
        var contractStatus = subInfo?.Status ?? pricingInfo?.SubscriptionStatus ?? (admin.IsActive ? "Active" : "Inactive");
        var contractStart = admin.Tenant?.CreatedAt ?? admin.CreatedAt;
        var contractEnd = pricingInfo?.SubscriptionEndDate ?? subInfo?.GracePeriodEndsAt ?? contractStart.AddYears(1);
        if (contractEnd <= DateTime.UtcNow)
        {
            contractEnd = DateTime.UtcNow.Date.AddMonths(6);
        }
        var daysRemaining = Math.Max(1, (int)(contractEnd - DateTime.UtcNow.Date).TotalDays);

        return new AccountContextResponse(
            profileDto,
            score,
            checklist,
            editionName,
            editionTierKey,
            contractStatus,
            contractStart,
            contractEnd,
            daysRemaining,
            pref.PrivacyBlurEnabled,
            pref.ThemeMode,
            pref.AccentHue,
            pref.InterfaceDensity,
            pref.OperatingTimezone,
            pref.TelemetryUnitSystem,
            delegations.Count(d => d.RevokedAtUtc == null && d.ExpiresAtUtc > DateTime.UtcNow),
            devices.Count(d => d.IsTrusted),
            passkeys.Count,
            credentials.Count(c => c.VerificationStatus == "Verified"),
            secProfile.SupportVerificationPin ?? string.Empty,
            secProfile.SupportPinExpiresAtUtc ?? DateTime.UtcNow.AddMinutes(15)
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountDossierQuery"/>.
/// Returns a complete superset of <see cref="AdminResponse"/> plus Tactical Identity, Multi-Club Memberships, and B2B2C Linked Athletes from the database.
/// </summary>
public sealed class GetAccountDossierQueryHandler
    : IRequestHandler<GetAccountDossierQuery, Result<AccountDossierResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    public GetAccountDossierQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        IAdminPasskeyRepository passkeyRepository,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _passkeyRepository = passkeyRepository;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    public async Task<Result<AccountDossierResponse>> Handle(
        GetAccountDossierQuery request,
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

        var mapped = _mapper.Map<AdminResponse>(admin);
        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin.TenantId, ct);
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin.TenantId, ct);
        var passkeys = await _passkeyRepository.GetByAdminIdAsync(adminId, ct);
        var credentials = await _sovereignRepository.GetCredentialsAsync(adminId, admin.TenantId, ct);
        var checklist = AccountSecurityScoreHelper.BuildChecklist(admin, secProfile, passkeys.Count, credentials.Count);
        var score = checklist.Where(c => c.Completed).Sum(c => c.Weight);

        var restricted = _currentUser.RestrictedFields is { Count: > 0 } rf
            ? new Dictionary<string, List<string>>(rf)
            : mapped.RestrictedFields;

        var primaryRoleName = mapped.Roles.FirstOrDefault()?.RoleNameEn;
        var dbMemberships = await _sovereignRepository.GetClubMembershipsAsync(adminId, admin.TenantId, primaryRoleName, ct);
        var memberships = dbMemberships
            .Select(m => new AccountClubMembershipDto(m.TenantId, m.ClubName, m.BranchName, m.RoleName, m.Status, m.IsPrimary))
            .ToList();

        var dbAthletes = await _sovereignRepository.GetLinkedAthletesAsync(adminId, admin.TenantId, ct);
        var linkedAthletes = dbAthletes
            .Select(a => new AccountLinkedAthleteDto(a.AthleteId, a.FullName, a.SquadOrCity, a.IdentifierCode, a.StatusText, a.Relationship))
            .ToList();

        return new AccountDossierResponse(
            mapped.Id,
            mapped.Username,
            mapped.FirstName,
            mapped.LastName,
            mapped.PhoneNumber,
            mapped.Email,
            mapped.ProfileImageUrl,
            mapped.IsActive,
            mapped.LastLoginAt,
            mapped.CreatedAt,
            mapped.ModifiedAt,
            mapped.Notes,
            mapped.Roles,
            mapped.Permissions,
            mapped.TenantId,
            mapped.TenantName,
            mapped.IsSuperAdmin,
            mapped.IsProtected,
            mapped.IsAccountActivated,
            mapped.MustChangePassword,
            mapped.IsTwoFactorEnabled,
            mapped.BackupCodesRemaining,
            mapped.IsPasswordExpired,
            mapped.DaysUntilPasswordExpiry,
            mapped.PasswordLastChanged,
            restricted,
            mapped.StaffCode,
            mapped.Bio,
            mapped.ClubAffiliation ?? mapped.TenantName,
            mapped.ActiveBranchName ?? admin.Tenant?.Address,
            mapped.EditionName ?? admin.Tenant?.EditionName,
            mapped.IsAvailableForOperations,
            score,
            mapped.CoachingLicensesJson,
            mapped.TacticalPhilosophyJson ?? pref.TacticalIdentityJson,
            mapped.AdminSettingsJson,
            pref.TacticalIdentityJson,
            memberships,
            linkedAthletes
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountCredentialsQuery"/>.
/// </summary>
public sealed class GetAccountCredentialsQueryHandler
    : IRequestHandler<GetAccountCredentialsQuery, Result<AccountCredentialsSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountCredentialsQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountCredentialsSliceDto>> Handle(
        GetAccountCredentialsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        if (admin is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Administrator not found.");
        }

        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin.TenantId, ct);
        var creds = await _sovereignRepository.GetCredentialsAsync(adminId, admin.TenantId, ct);

        var items = creds.Select(c =>
        {
            var zones = AccountSecurityScoreHelper.ParseStringList(c.StadiumZonesJson);
            int? daysLeft = c.ExpiresAtUtc.HasValue
                ? (int)Math.Ceiling((c.ExpiresAtUtc.Value - DateTime.UtcNow).TotalDays)
                : null;
            return new AdminCredentialItemDto(
                c.Id,
                c.Category,
                c.IssuingBody,
                c.CredentialTitle,
                c.CertificateNumber,
                c.IssuedAtUtc,
                c.ExpiresAtUtc,
                daysLeft,
                c.VerificationStatus,
                c.AttachmentUrl,
                zones
            );
        }).ToList();

        var allZones = items
            .SelectMany(i => i.StadiumZones)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var qrPayload = $"SCRIPE-PASS://v3/{adminId:N}/{SovereignAccountSecurityEvaluator.HashSha256(adminId.ToString())[..16]}";

        return new AccountCredentialsSliceDto(
            items,
            secProfile.SigningKeyPublicPem,
            secProfile.DigitalSealSvg ?? string.Empty,
            !string.IsNullOrEmpty(secProfile.SigningPinHash),
            qrPayload,
            "O+",
            $"FIFA-ID-{adminId.ToString("N")[..8].ToUpperInvariant()}",
            allZones
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountSecurityQuery"/>.
/// </summary>
public sealed class GetAccountSecurityQueryHandler
    : IRequestHandler<GetAccountSecurityQuery, Result<AccountSecuritySliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly ISovereignAccountSecurityEvaluator _securityEvaluator;
    private readonly ICurrentUser _currentUser;

    public GetAccountSecurityQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        IAdminPasskeyRepository passkeyRepository,
        ISovereignAccountSecurityEvaluator securityEvaluator,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _passkeyRepository = passkeyRepository;
        _securityEvaluator = securityEvaluator;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountSecuritySliceDto>> Handle(
        GetAccountSecurityQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        if (admin is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Administrator not found.");
        }

        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin.TenantId, ct);
        var passkeys = await _passkeyRepository.GetByAdminIdAsync(adminId, ct);
        var creds = await _sovereignRepository.GetCredentialsAsync(adminId, admin.TenantId, ct);
        var cidrs = AccountSecurityScoreHelper.ParseStringList(secProfile.AllowedCidrsJson);
        var checklist = AccountSecurityScoreHelper.BuildChecklist(admin, secProfile, passkeys.Count, creds.Count);
        var score = checklist.Where(c => c.Completed).Sum(c => c.Weight);
        var backupRemaining = AccountSecurityScoreHelper.ParseStringList(admin.BackupCodesJson).Count;

        return new AccountSecuritySliceDto(
            admin.IsTwoFactorEnabled,
            backupRemaining,
            secProfile.TravelShieldEnabled,
            secProfile.TravelShieldExpiresAtUtc,
            cidrs,
            !string.IsNullOrEmpty(secProfile.DuressPinHash),
            _securityEvaluator.GetSudoExpirationUtc(adminId),
            score,
            passkeys.Count,
            checklist
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountSessionsQuery"/>.
/// </summary>
public sealed class GetAccountSessionsQueryHandler
    : IRequestHandler<GetAccountSessionsQuery, Result<AccountSessionsSliceDto>>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountSessionsQueryHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IAdminRepository adminRepository,
        ICurrentUser currentUser
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _adminRepository = adminRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountSessionsSliceDto>> Handle(
        GetAccountSessionsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        var activeTokens = await _refreshTokenRepository.GetActiveByAdminIdAsync(adminId, ct);
        var tenantLocation = admin?.Tenant?.Address ?? admin?.Tenant?.CountryCode ?? "UTC";

        var nodes = activeTokens
            .Take(10)
            .Select((token, idx) => new AccountSessionNodeDto(
                token.Id,
                string.IsNullOrWhiteSpace(token.DeviceInfo) ? $"Session #{idx + 1}" : token.DeviceInfo,
                string.IsNullOrWhiteSpace(token.DeviceInfo) ? "Web Session" : token.DeviceInfo,
                token.IpAddress ?? string.Empty,
                tenantLocation,
                "Verified Network",
                30.0444,
                31.2357,
                idx == 0,
                false,
                12,
                token.CreatedAt,
                token.CreatedAt
            ))
            .ToList();

        var pairingToken = $"SCRIPE-COACH-PAIR://{adminId:N}/{DateTime.UtcNow.Ticks:X}";
        return new AccountSessionsSliceDto(
            nodes,
            pairingToken,
            DateTime.UtcNow.AddMinutes(5),
            nodes.Any(n => n.IsImpossibleTravelAnomaly)
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountDevicesQuery"/>.
/// </summary>
public sealed class GetAccountDevicesQueryHandler
    : IRequestHandler<GetAccountDevicesQuery, Result<AccountDevicesSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountDevicesQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountDevicesSliceDto>> Handle(
        GetAccountDevicesQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var devices = await _sovereignRepository.GetDevicesAsync(adminId, admin?.TenantId, ct);

        var items = devices.Select(d => new AdminDeviceItemDto(
            d.Id,
            d.DeviceName,
            d.DeviceCategory,
            d.PlatformOs,
            d.HardwareFingerprint,
            d.PostureScore,
            d.IsTrusted,
            d.LastOfflineSyncAtUtc,
            AccountSecurityScoreHelper.ParseStringList(d.OfflinePackagesJson)
        )).ToList();

        return new AccountDevicesSliceDto(
            items,
            items.Count(i => i.DeviceCategory == "PitchTablet"),
            items.Count(i => i.DeviceCategory == "WearableBridge"),
            "AES-256-GCM",
            items.Count > 0 ? items.Max(i => i.LastOfflineSyncAtUtc) : null
        );
    }
}

/// <summary>
/// Shared helper for computing the Sovereign Account Security Posture Ring and parsing JSON arrays safely.
/// </summary>
internal static class AccountSecurityScoreHelper
{
    public static IReadOnlyList<SecurityChecklistItemDto> BuildChecklist(
        Identity.Domain.Entities.Admin admin,
        Identity.Domain.Entities.AdminSecurityProfile secProfile,
        int passkeysCount,
        int credentialsCount
    )
    {
        return new List<SecurityChecklistItemDto>
        {
            new("passkey", "W3C WebAuthn L3 Hardware Passkey Enrolled", passkeysCount > 0, 25, "/account/security"),
            new("totp", "TOTP Authenticator & Backup Codes Active", admin.IsTwoFactorEnabled, 25, "/account/security"),
            new("seal", "Cryptographic Approval Seal & Key Registered", !string.IsNullOrEmpty(secProfile.SigningKeyPublicPem), 20, "/account/credentials"),
            new("cidrs", "Trusted Stadium / HQ Geo-Fence Subnets Configured", !string.IsNullOrEmpty(secProfile.AllowedCidrsJson) && secProfile.AllowedCidrsJson != "[]", 15, "/account/security"),
            new("credentials", "Verified UEFA / FIFA Coaching & SafeSport Credentials", credentialsCount > 0, 15, "/account/credentials"),
        };
    }

    public static IReadOnlyList<string> ParseStringList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<string>();
        }
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? (IReadOnlyList<string>)Array.Empty<string>();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }
}
