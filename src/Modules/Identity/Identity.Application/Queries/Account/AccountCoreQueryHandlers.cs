using System.Text.Json;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
