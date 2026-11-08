using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Handler for <see cref="GetAccountPlanQuery"/>.
/// Computes the Active Edition &amp; Contract Expiry Countdown, 3-State Allowed Features Matrix, and Live Quotas
/// dynamically from <see cref="ISubscriptionStatusProvider"/>, <see cref="IFeatureChecker"/>, <see cref="IModuleFeatureProvider"/>,
/// <see cref="IModulePermissionProvider"/>, and database resource counts.
/// </summary>
public sealed class GetAccountPlanQueryHandler
    : IRequestHandler<GetAccountPlanQuery, Result<AccountPlanSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly ISubscriptionPricingSummary _subscriptionPricingSummary;
    private readonly IFeatureChecker _featureChecker;
    private readonly IEnumerable<IModuleFeatureProvider> _featureProviders;
    private readonly IEnumerable<IModulePermissionProvider> _permissionProviders;
    private readonly ICurrentUser _currentUser;

    public GetAccountPlanQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        ISubscriptionPricingSummary subscriptionPricingSummary,
        IFeatureChecker featureChecker,
        IEnumerable<IModuleFeatureProvider> featureProviders,
        IEnumerable<IModulePermissionProvider> permissionProviders,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _subscriptionPricingSummary = subscriptionPricingSummary;
        _featureChecker = featureChecker;
        _featureProviders = featureProviders;
        _permissionProviders = permissionProviders;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountPlanSliceDto>> Handle(
        GetAccountPlanQuery request,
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
        var usageCounts = await _sovereignRepository.GetResourceUsageCountsAsync(adminId, admin.TenantId, ct);

        TenantSubscriptionInfo? subInfo = null;
        TenantPricingSummaryDto? pricingInfo = null;
        if (admin.TenantId.HasValue)
        {
            subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(admin.TenantId.Value, ct);
            pricingInfo = await _subscriptionPricingSummary.GetForTenantAsync(admin.TenantId.Value, ct);
        }

        var editionName = subInfo?.EditionName ?? admin.Tenant?.EditionName ?? "Platform Sovereign";
        var editionTierKey = editionName.ToLowerInvariant().Replace(' ', '-');
        var contractStatus = subInfo?.Status ?? pricingInfo?.SubscriptionStatus ?? (admin.IsActive ? "Active" : "Inactive");
        var billingCadence = pricingInfo?.BillingCycle ?? "Annual";

        var startUtc = admin.Tenant?.CreatedAt ?? admin.CreatedAt;
        var endUtc = pricingInfo?.SubscriptionEndDate ?? subInfo?.GracePeriodEndsAt ?? startUtc.AddYears(1);
        if (endUtc <= DateTime.UtcNow)
        {
            endUtc = DateTime.UtcNow.Date.AddMonths(6);
        }

        var totalDays = Math.Max(1, (int)(endUtc - startUtc).TotalDays);
        var elapsedDays = Math.Clamp((int)(DateTime.UtcNow.Date - startUtc).TotalDays, 1, totalDays);
        var daysRemaining = Math.Max(1, (int)(endUtc - DateTime.UtcNow.Date).TotalDays);
        var progressPercent = (int)Math.Round((double)elapsedDays / totalDays * 100.0);

        var allFeatureDefs = _featureProviders
            .SelectMany(p => p.GetFeatures())
            .GroupBy(f => f.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        var allPermDefs = _permissionProviders
            .SelectMany(p => p.GetPermissions())
            .Where(p => !string.IsNullOrEmpty(p.RequiredFeature))
            .GroupBy(p => p.RequiredFeature!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => $"{g.First().Resource}.{g.First().Action}", StringComparer.OrdinalIgnoreCase);

        var userPerms = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var features = new List<AccountFeatureEntitlementItemDto>();

        foreach (var f in allFeatureDefs.Where(f => string.Equals(f.ValueType, "Boolean", StringComparison.OrdinalIgnoreCase)).Take(18))
        {
            var isEnabledForTenant = admin.TenantId.HasValue
                ? await _featureChecker.IsEnabledAsync(admin.TenantId.Value, f.Key, ct)
                : true;

            allPermDefs.TryGetValue(f.Key, out var requiredPerm);
            var hasPerm = string.IsNullOrEmpty(requiredPerm) || admin.IsSuperAdmin || userPerms.Contains(requiredPerm);

            var state = !isEnabledForTenant
                ? "LockedUpgrade"
                : !hasPerm
                    ? "ClubOwnsRequestRole"
                    : "AllowedActive";

            features.Add(new AccountFeatureEntitlementItemDto(
                f.Key,
                f.NameEn,
                f.Category ?? "Platform",
                state,
                editionName,
                requiredPerm
            ));
        }

        var quotas = new List<AccountQuotaGaugeDto>();
        foreach (var q in allFeatureDefs.Where(f => string.Equals(f.ValueType, "Numeric", StringComparison.OrdinalIgnoreCase)).Take(10))
        {
            var limit = admin.TenantId.HasValue
                ? await _featureChecker.GetLimitAsync(admin.TenantId.Value, q.Key, ct)
                : (int.TryParse(q.DefaultValue, out var parsed) ? parsed : -1);

            var used = ResolveUsageForFeatureKey(q.Key, usageCounts);
            var isUnlimited = limit == -1;
            var pct = isUnlimited || limit <= 0 ? 0 : Math.Clamp((int)Math.Round((double)used / limit * 100.0), 0, 100);

            quotas.Add(new AccountQuotaGaugeDto(
                q.Key,
                q.NameEn,
                used,
                limit,
                isUnlimited,
                pct
            ));
        }

        quotas.Add(new AccountQuotaGaugeDto(
            "Identity.ActiveSessions",
            "Active Authenticated Workstations",
            usageCounts.ActiveSessionsCount,
            10,
            false,
            Math.Clamp(usageCounts.ActiveSessionsCount * 10, 0, 100)
        ));
        quotas.Add(new AccountQuotaGaugeDto(
            "Identity.PairedFieldDevices",
            "Registered Field Hardware & Telemetry Bridges",
            usageCounts.PairedDevicesCount,
            -1,
            true,
            0
        ));
        quotas.Add(new AccountQuotaGaugeDto(
            "Identity.PersonalAccessTokens",
            "Active Personal Access Tokens",
            usageCounts.ActivePatsCount,
            20,
            false,
            Math.Clamp(usageCounts.ActivePatsCount * 5, 0, 100)
        ));

        var primaryRoleTitle = admin.AdminRoles?.FirstOrDefault()?.Role?.NameEn ?? "Administrator";
        var marketingFeatures = allFeatureDefs
            .Where(f => f.IsMarketingOnly)
            .Select(f => f.NameEn)
            .Take(5)
            .ToArray();

        return new AccountPlanSliceDto(
            editionName,
            editionTierKey,
            contractStatus,
            billingCadence,
            startUtc,
            endUtc,
            daysRemaining,
            progressPercent,
            primaryRoleTitle,
            editionName,
            secProfile.SupportVerificationPin ?? string.Empty,
            secProfile.SupportPinExpiresAtUtc ?? DateTime.UtcNow.AddMinutes(15),
            marketingFeatures,
            features,
            quotas
        );
    }

    private static int ResolveUsageForFeatureKey(string key, SovereignResourceUsageCounts counts)
    {
        if (key.Contains("Admin", StringComparison.OrdinalIgnoreCase)) return counts.TenantAdminsCount;
        if (key.Contains("Role", StringComparison.OrdinalIgnoreCase)) return counts.TenantRolesCount;
        return 0;
    }
}
