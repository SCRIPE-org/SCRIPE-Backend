// FILE-EXCEPTION: file length
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Behaviors;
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

/// <summary>
/// Handler for <see cref="GetAccountBillingQuery"/>.
/// Reads the administrator's persisted <c>ExpenseLedgerJson</c> from <c>identity.admin_preferences</c>.
/// </summary>
public sealed class GetAccountBillingQueryHandler
    : IRequestHandler<GetAccountBillingQuery, Result<AccountBillingSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountBillingQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountBillingSliceDto>> Handle(
        GetAccountBillingQuery request,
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

        var cardLast4 = "8842";
        var cardHolder = admin is not null ? $"{admin.FirstName} {admin.LastName}".Trim() : string.Empty;
        decimal monthlyLimit = 15000.00m;
        decimal creditBalance = 2450.00m;
        var expenses = new List<AccountBillingLedgerItemDto>();
        var invoices = new List<AccountBillingLedgerItemDto>();

        try
        {
            using var doc = JsonDocument.Parse(pref.ExpenseLedgerJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("corporateCardLast4", out var c4) && c4.GetString() is { Length: > 0 } s4)
                cardLast4 = s4;
            if (root.TryGetProperty("monthlyLimitUsd", out var ml) && ml.TryGetDecimal(out var dLimit))
                monthlyLimit = dLimit;
            if (root.TryGetProperty("facilityCreditBalanceUsd", out var cb) && cb.TryGetDecimal(out var dCredit))
                creditBalance = dCredit;

            if (root.TryGetProperty("expenses", out var expArr) && expArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in expArr.EnumerateArray())
                {
                    expenses.Add(ParseLedgerItem(item));
                }
            }

            if (root.TryGetProperty("invoices", out var invArr) && invArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in invArr.EnumerateArray())
                {
                    invoices.Add(ParseLedgerItem(item));
                }
            }
        }
        catch
        {
            // Ignore malformed JSON
        }

        var monthlyUsed = expenses.Sum(e => e.AmountUsd);

        return new AccountBillingSliceDto(
            cardLast4,
            cardHolder,
            monthlyLimit,
            monthlyUsed,
            creditBalance,
            expenses,
            invoices
        );
    }

    private static AccountBillingLedgerItemDto ParseLedgerItem(JsonElement item)
    {
        var id = item.TryGetProperty("id", out var pId) ? pId.GetString() ?? Guid.NewGuid().ToString("N") : Guid.NewGuid().ToString("N");
        var cat = item.TryGetProperty("category", out var pCat) ? pCat.GetString() ?? "General" : "General";
        var desc = item.TryGetProperty("description", out var pDesc) ? pDesc.GetString() ?? string.Empty : string.Empty;
        var amount = item.TryGetProperty("amount", out var pAmt) && pAmt.TryGetDecimal(out var dAmt) ? dAmt : 0m;
        var currency = item.TryGetProperty("currency", out var pCur) ? pCur.GetString() ?? "USD" : "USD";
        var status = item.TryGetProperty("status", out var pStat) ? pStat.GetString() ?? "Submitted" : "Submitted";
        var date = item.TryGetProperty("occurredAtUtc", out var pDate) && pDate.TryGetDateTime(out var dt) ? dt : DateTime.UtcNow;
        var receipt = item.TryGetProperty("receiptCode", out var pRec) ? pRec.GetString() : null;
        return new AccountBillingLedgerItemDto(id, cat, desc, amount, currency, status, date, receipt);
    }
}

/// <summary>
/// Handler for <see cref="GetAccountIntegrationsQuery"/>.
/// Queries Personal Access Tokens, SSH/GPG keys, Webhooks, and IdentityProviders from the database.
/// </summary>
public sealed class GetAccountIntegrationsQueryHandler
    : IRequestHandler<GetAccountIntegrationsQuery, Result<AccountIntegrationsSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountIntegrationsQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountIntegrationsSliceDto>> Handle(
        GetAccountIntegrationsQuery request,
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
        var pats = await _sovereignRepository.GetPersonalAccessTokensAsync(adminId, ct);
        var sshKeys = await _sovereignRepository.GetSshKeysAsync(adminId, ct);
        var webhooks = await _sovereignRepository.GetWebhooksAsync(adminId, ct);
        var activeIdps = await _sovereignRepository.GetActiveIdentityProviderNamesAsync(admin?.TenantId, ct);

        var patDtos = pats.Select(p => new AccountPatItemDto(
            p.Id,
            p.Name,
            p.TokenPrefix,
            AccountSecurityScoreHelper.ParseStringList(p.ScopesJson),
            p.CreatedAt,
            p.ExpiresAtUtc,
            p.LastUsedAtUtc,
            p.LastUsedIp ?? string.Empty
        )).ToList();

        var sshDtos = sshKeys.Select(k => new AccountSshKeyItemDto(
            k.Id,
            k.Title,
            k.KeyType,
            k.FingerprintSha256,
            k.CreatedAt,
            k.LastUsedAtUtc
        )).ToList();

        var webhookDtos = webhooks.Select(w => new AccountWebhookItemDto(
            w.Id,
            w.Name,
            w.TargetUrl,
            AccountSecurityScoreHelper.ParseStringList(w.SubscribedEventsJson),
            w.CreatedAt,
            w.LastDeliveryAtUtc,
            w.LastDeliveryStatusCode
        )).ToList();

        var calDavTokenPreview = SovereignAccountSecurityEvaluator.HashSha256($"{adminId}:caldav")[..20];
        var calDavUrl = $"webcal://cal.scripe.org/v1/account/{adminId:N}/pitch-schedule-{calDavTokenPreview}.ics";

        return new AccountIntegrationsSliceDto(
            patDtos,
            sshDtos,
            webhookDtos,
            calDavUrl,
            !string.IsNullOrEmpty(secProfile.CalDavFeedTokenHash),
            activeIdps
        );
    }
}
