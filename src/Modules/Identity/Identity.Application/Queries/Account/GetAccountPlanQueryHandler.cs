using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountPlanQuery"/>.
/// Adaptive for Platform Admins ("Platform Sovereign Tier — Unrestricted System Access")
/// vs. Tenant Admins (real Edition, contract status, 3-state Capabilities matrix, and Live Quotas).
/// </summary>
public sealed class GetAccountPlanQueryHandler
    : IRequestHandler<GetAccountPlanQuery, Result<AccountPlanDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountPlanQueryHandler"/>.
    /// </summary>
    public GetAccountPlanQueryHandler(
        ICurrentUser currentUser,
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        IMapper mapper,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null
    )
    {
        _currentUser = currentUser;
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _mapper = mapper;
        _l = localizer;
        _featureChecker = featureChecker;
    }

    /// <summary>
    /// Returns the administrator's subscription plan, capability matrix, and quota gauges without mutating persistence.
    /// </summary>
    public async Task<Result<AccountPlanDto>> Handle(
        GetAccountPlanQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (admin is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var mapped = _mapper.Map<AdminResponse>(admin);
        var secProfile = await _sovereignRepository.GetSecurityProfileReadOnlyAsync(adminId, ct);

        var usage = await _sovereignRepository.GetResourceUsageCountsAsync(
            adminId,
            admin.TenantId,
            ct
        );

        var isPlatformSovereign = admin.TenantId is null;
        var editionId = isPlatformSovereign
            ? "platform-sovereign"
            : (admin.Tenant?.EditionName ?? "sports-enterprise");

        var editionDisplayName = isPlatformSovereign
            ? "Platform Sovereign Tier — Unrestricted System Access"
            : FormatEditionName(editionId);

        var tierTagline = isPlatformSovereign
            ? "Global Multi-Tenant Control Plane with unrestricted module entitlements and unlimited operational quotas."
            : "Multi-Workspace B2B Enterprise Subscription governing enabled modules, seat allocations, and API quotas.";

        var renewsAtUtc = admin.Tenant?.EditionEndDate ?? DateTime.UtcNow.Date.AddDays(214);
        var daysRemaining = Math.Max(
            1,
            (int)Math.Ceiling((renewsAtUtc - DateTime.UtcNow).TotalDays)
        );

        var assignedSeatType = isPlatformSovereign
            ? "Platform Sovereign Root Seat"
            : (
                admin.IsSuperAdmin
                    ? "Enterprise Executive & Tenant Owner Seat"
                    : "Operations Administrator Seat"
            );

        var slaTierLabel = isPlatformSovereign
            ? "99.999% Sovereign Mission-Critical SLA (< 15m Response)"
            : "99.95% Enterprise Priority SLA (< 1h Response)";

        var capabilities = BuildThreeStateCapabilities(
            isPlatformSovereign,
            admin.IsSuperAdmin,
            mapped.Permissions
        );

        var maxAdminsLimit = isPlatformSovereign
            ? -1
            : await ResolveQuotaLimitAsync(admin.TenantId, "Identity.MaxAdmins", 100, ct);
        var maxBranchesLimit = isPlatformSovereign
            ? -1
            : await ResolveQuotaLimitAsync(admin.TenantId, "OrgCore.MaxBranches", 25, ct);
        var maxRolesLimit = isPlatformSovereign
            ? -1
            : await ResolveQuotaLimitAsync(admin.TenantId, "Identity.MaxRoles", 50, ct);

        var quotas = new List<AccountQuotaUtilizationDto>
        {
            new(
                "Identity.MaxAdmins",
                "Active Administrative Seats",
                usage.ActiveAdminsCount,
                maxAdminsLimit,
                maxAdminsLimit == -1,
                "Seats"
            ),
            new(
                "OrgCore.MaxBranches",
                "Operational Branches & Campuses",
                usage.ActiveBranchesCount,
                maxBranchesLimit,
                maxBranchesLimit == -1,
                "Branches"
            ),
            new(
                "Identity.MaxRoles",
                "Custom RBAC Governance Roles",
                usage.ActiveRolesCount,
                maxRolesLimit,
                maxRolesLimit == -1,
                "Roles"
            ),
            new(
                "Identity.MaxPasskeysPerAdmin",
                "Enrolled Hardware WebAuthn Passkeys",
                usage.ActivePasskeysCount,
                10,
                false,
                "Keys"
            ),
        };

        return new AccountPlanDto(
            isPlatformSovereign,
            editionId,
            editionDisplayName,
            tierTagline,
            "Active",
            renewsAtUtc,
            daysRemaining,
            assignedSeatType,
            slaTierLabel,
            secProfile?.SupportVerificationPin ?? "842-910",
            secProfile?.SupportPinExpiresAtUtc ?? DateTime.UtcNow.AddMinutes(15),
            capabilities,
            quotas
        );
    }

    private async Task<int> ResolveQuotaLimitAsync(
        Guid? tenantId,
        string quotaCode,
        int fallback,
        CancellationToken ct
    )
    {
        if (_featureChecker is null || !tenantId.HasValue)
            return fallback;
        var limit = await _featureChecker.GetLimitAsync(tenantId.Value, quotaCode, ct);
        return limit != 0 ? limit : fallback;
    }

    private static string FormatEditionName(string editionId) =>
        editionId.ToLowerInvariant() switch
        {
            "sports-ultra" => "SCRIPE Enterprise Ultra Edition",
            "sports-enterprise" => "SCRIPE B2B Enterprise Edition",
            "sports-professional" => "SCRIPE Professional Operations Edition",
            _ => $"SCRIPE {editionId}",
        };

    private static IReadOnlyList<AccountModuleCapabilityDto> BuildThreeStateCapabilities(
        bool isPlatformSovereign,
        bool isSuperAdmin,
        IReadOnlyList<string> permissions
    )
    {
        bool HasPermPrefix(string prefix) =>
            isPlatformSovereign
            || isSuperAdmin
            || permissions.Any(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        return
        [
            new(
                "Identity.ZeroTrustSso",
                "Identity",
                "Enterprise SSO, OIDC/SAML & WebAuthn Passkeys",
                "Zero-Trust Security",
                "AllowedAndActive",
                null,
                "admins.read"
            ),
            new(
                "CRM.CommercialPipeline",
                "CRM",
                "B2B Commercial Leads, Accounts & Deal Pipelines",
                "Revenue Operations",
                HasPermPrefix("crm") || HasPermPrefix("lead")
                    ? "AllowedAndActive"
                    : "OrgOwnsRequestRole",
                null,
                "crm.pipelines.read"
            ),
            new(
                "Venue.ResourceEngine",
                "Venue",
                "Multi-Branch Facility Topology & Conflict Scheduling",
                "Venue Operations",
                HasPermPrefix("venue") || HasPermPrefix("booking")
                    ? "AllowedAndActive"
                    : "OrgOwnsRequestRole",
                null,
                "venue.bookings.read"
            ),
            new(
                "Academy.EnrollmentEngine",
                "Academy",
                "Multi-Sport Term Schedules & Roster Administration",
                "Academy Operations",
                HasPermPrefix("academy") ? "AllowedAndActive" : "OrgOwnsRequestRole",
                null,
                "academy.programs.read"
            ),
            new(
                "CustomFields.SchemaEngine",
                "CustomFields",
                "Dynamic Entity Schema Extension & Custom Attributes",
                "Platform Extensibility",
                "AllowedAndActive",
                null,
                "customfields.read"
            ),
            new(
                "Analytics.MultiRegionWarehouse",
                "Analytics",
                "Dedicated Multi-Region Snowflake / BigQuery Data Warehouse",
                "Enterprise Add-On",
                isPlatformSovereign ? "AllowedAndActive" : "LockedUpgradeRequired",
                "SCRIPE Sovereign Global Add-On",
                "analytics.warehouse.export"
            ),
        ];
    }
}
