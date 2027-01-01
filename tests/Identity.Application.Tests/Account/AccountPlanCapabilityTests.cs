using Core.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit tests verifying AccountPlan real quota keys (zero fake fallbacks),
/// conditional module quotas, and dynamic feature-backed capabilities excluding unshipped modules.
/// </summary>
public sealed class AccountPlanCapabilityTests
{
    private readonly SovereignAccountTestContext _ctx = new();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker, ITenantCredentialLimitSource>();
    private readonly IActiveApiKeyCountReader _keys = Substitute.For<IActiveApiKeyCountReader>();
    private readonly IActivePersonalTokenCountReader _tokens = Substitute.For<IActivePersonalTokenCountReader>();
    private readonly IQuotaCounterService _quotaCounter = Substitute.For<IQuotaCounterService>();

    [Fact]
    public async Task GetAccountPlan_TenantUser_ShouldUseCanonicalQuotaKeysAndNeverEmitFakeFallbacks()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupTenantUser(userId, tenantId);

        _featureChecker
            .GetLimitAsync(tenantId, "Identity.Users.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(0);
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "Identity.CustomerAccounts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(250);
        _featureChecker
            .GetLimitAsync(tenantId, "Identity.Roles.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(12);
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "OrganizationCore.Branches.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        _quotaCounter
            .GetQuotaStatusAsync(
                tenantId,
                QuotaResourceTypes.CustomerAccount,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new QuotaStatusSnapshot(
                    IsEnforced: true,
                    Used: 41,
                    Reserved: 2,
                    MaxLimit: 250,
                    RemainingSlots: 207
                )
            );

        var handler = CreatePlanHandler();
        var result = await handler.Handle(new GetAccountPlanQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var quotas = result.Value.Quotas;

        Assert.DoesNotContain(quotas, q =>
            q.QuotaCode
                is "Identity.MaxUsers"
                    or "OrgCore.MaxBranches"
                    or "Identity.MaxRoles"
                    or "Identity.MaxPasskeysPerUser"
        );

        var usersQuota = Assert.Single(quotas, q => q.QuotaCode == "Identity.Users.MaxPerTenant");
        Assert.Equal(0, usersQuota.Limit);
        Assert.False(usersQuota.IsUnlimited);
        Assert.Equal("edition", usersQuota.Source);

        var customerAccountsQuota = Assert.Single(quotas, q =>
            q.QuotaCode == "Identity.CustomerAccounts.MaxPerTenant"
        );
        Assert.Equal(250, customerAccountsQuota.Limit);
        Assert.Equal(43, customerAccountsQuota.CurrentUsage);

        var branchesQuota = Assert.Single(quotas, q =>
            q.QuotaCode == "OrganizationCore.Branches.MaxPerTenant"
        );
        Assert.True(branchesQuota.IsUnlimited);
        Assert.Equal(-1, branchesQuota.Limit);
    }

    [Fact]
    public async Task GetAccountPlan_ShouldIncludeConditionalQuotasOnlyForEnabledModules()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupTenantUser(userId, tenantId);

        // Disable Venue, CRM, Integrations
        _featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        var handler = CreatePlanHandler();

        var disabledPlan = await handler.Handle(new GetAccountPlanQuery(), CancellationToken.None);
        Assert.True(disabledPlan.IsSuccess);
        Assert.DoesNotContain(disabledPlan.Value.Quotas, q =>
            q.QuotaCode.StartsWith("Venue.", StringComparison.Ordinal)
        );
        Assert.DoesNotContain(disabledPlan.Value.Quotas, q =>
            q.QuotaCode.StartsWith("CRM.", StringComparison.Ordinal)
        );
        Assert.DoesNotContain(disabledPlan.Value.Quotas, q =>
            q.QuotaCode.StartsWith("Academy.", StringComparison.Ordinal)
        );
        Assert.DoesNotContain(disabledPlan.Value.Quotas, q =>
            q.QuotaCode == "Integrations.ApiKeys.MaxPerTenant"
        );

        // Enable Integrations + Venue + CRM + Academy
        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.Access", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "Integrations.ApiKeys.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "Venue.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "Academy.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "Integrations.ApiKeys.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(5);
        _featureChecker
            .GetLimitAsync(tenantId, "Venue.MaxFacilities", Arg.Any<CancellationToken>())
            .Returns(3);
        _featureChecker
            .GetLimitAsync(tenantId, "Venue.MaxBookableResources", Arg.Any<CancellationToken>())
            .Returns(15);
        _featureChecker
            .GetLimitAsync(tenantId, "Venue.MaxReservationsPerMonth", Arg.Any<CancellationToken>())
            .Returns(500);
        _featureChecker
            .GetLimitAsync(tenantId, "CRM.MaxPipelines", Arg.Any<CancellationToken>())
            .Returns(2);
        _featureChecker
            .GetLimitAsync(tenantId, "CRM.MaxLeads", Arg.Any<CancellationToken>())
            .Returns(-1);
        _featureChecker
            .GetLimitAsync(tenantId, "Academy.MaxAthletes", Arg.Any<CancellationToken>())
            .Returns(250);
        _featureChecker
            .GetLimitAsync(tenantId, "Academy.MaxPrograms", Arg.Any<CancellationToken>())
            .Returns(10);
        _featureChecker
            .GetLimitAsync(tenantId, "Academy.MaxTrainingGroups", Arg.Any<CancellationToken>())
            .Returns(20);

        ((ITenantCredentialLimitSource)_featureChecker)
            .GetCredentialLimitAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(5);
        _keys.CountActiveAsync(tenantId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(1);
        _tokens.CountActiveAsync(tenantId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(2);
        var enabledPlan = await handler.Handle(new GetAccountPlanQuery(), CancellationToken.None);
        Assert.True(enabledPlan.IsSuccess);
        Assert.Contains(enabledPlan.Value.Quotas, q =>
            q.QuotaCode == "Integrations.ApiKeys.MaxPerTenant" && q.Limit == 5 && q.CurrentUsage == 3
        );
        Assert.Contains(enabledPlan.Value.Quotas, q =>
            q.QuotaCode == "Venue.MaxFacilities" && q.Limit == 3
        );
        Assert.Contains(enabledPlan.Value.Quotas, q =>
            q.QuotaCode == "Venue.MaxBookableResources" && q.Limit == 15
        );
        Assert.Contains(enabledPlan.Value.Quotas, q =>
            q.QuotaCode == "Venue.MaxReservationsPerMonth" && q.Limit == 500
        );
        Assert.Contains(enabledPlan.Value.Quotas, q =>
            q.QuotaCode == "CRM.MaxPipelines" && q.Limit == 2
        );
        Assert.Contains(enabledPlan.Value.Quotas, q =>
            q.QuotaCode == "CRM.MaxLeads" && q.IsUnlimited
        );
        Assert.Contains(enabledPlan.Value.Quotas, q =>
            q.QuotaCode == "Academy.MaxAthletes" && q.Limit == 250
        );
        Assert.Contains(enabledPlan.Value.Quotas, q =>
            q.QuotaCode == "Academy.MaxPrograms" && q.Limit == 10
        );
        Assert.Contains(enabledPlan.Value.Quotas, q =>
            q.QuotaCode == "Academy.MaxTrainingGroups" && q.Limit == 20
        );
    }

    [Fact]
    public async Task GetAccountPlan_Capabilities_ShouldOmitUnshippedModulesAndLockDisabledModules()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupTenantUser(userId, tenantId);

        _featureChecker
            .IsEnabledAsync(tenantId, "Analytics.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "Venue.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        _featureChecker
            .IsEnabledAsync(tenantId, "Academy.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        _featureChecker
            .IsEnabledAsync(tenantId, "FootballIntelligence.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var handler = CreatePlanHandler();
        var result = await handler.Handle(new GetAccountPlanQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var caps = result.Value.Capabilities;
        Assert.DoesNotContain(caps, c => c.ModuleName == "FootballIntelligence");
        Assert.Contains(caps, c =>
            c.ModuleName == "Academy"
            && c.AccessState == "LockedUpgradeRequired"
            && c.RequiredPermissionCode == "academy-programs.view"
        );
        Assert.Contains(caps, c =>
            c.ModuleName == "Venue" && c.AccessState == "LockedUpgradeRequired"
        );
        Assert.Contains(caps, c =>
            c.ModuleName == "Analytics" && c.AccessState == "AllowedAndActive"
        );
        Assert.Contains(caps, c =>
            c.ModuleName == "OrganizationCore" && c.AccessState == "LockedUpgradeRequired"
        );
        Assert.Contains(caps, c =>
            c.ModuleName == "Finance" && c.AccessState == "LockedUpgradeRequired"
        );
        Assert.Contains(caps, c =>
            c.ModuleName == "CatalogPricing" && c.AccessState == "LockedUpgradeRequired"
        );
        Assert.Contains(caps, c =>
            c.ModuleName == "SportsCore" && c.AccessState == "LockedUpgradeRequired"
        );
    }

    [Theory]
    [InlineData("enterprise-core", "SCRIPE Enterprise Core")]
    [InlineData("enterprise-commerce", "SCRIPE Enterprise Commerce")]
    [InlineData("sports-pro", "SCRIPE Club Pro")]
    [InlineData("sports-enterprise", "SCRIPE Enterprise Stadium")]
    [InlineData("scripe-internal", "SCRIPE Internal")]
    public async Task GetAccountPlan_FormatEditionName_MapsNeutralAndSportsEditionsCleanly(
        string editionName,
        string expectedDisplayName
    )
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupTenantUser(userId, tenantId, editionName);

        var handler = CreatePlanHandler();
        var result = await handler.Handle(new GetAccountPlanQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedDisplayName, result.Value.EditionDisplayName);
    }

    [Fact]
    public async Task FilterCapabilitiesByFeaturesAsync_FailsClosedOnDisabledAndUnmappedModules()
    {
        var tenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .IsEnabledAsync(tenantId, "Finance.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .IsEnabledAsync(
                tenantId,
                "Entitlements.TenantPlans.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "users.view",
            "crm.leads.view",
            "finance.receivables.view",
            "tenant_plans.view",
            "catalog-pricing.view-commercials.execute",
            "hrms.staff-members.view",
            "branches.view",
            "sports-core.sports.view",
            "plugins_catalog.view",
            "applistings.view",
            "futuremodule.secret.execute",
        };

        AccountPatScopeOptionDto Option(string code, string moduleKey) =>
            new(code, code, moduleKey, null, false);

        var capability = new AccountScopePolicyHelper.CallerCapabilityContext(
            IsPlatformUser: false,
            EffectivePermissions: permissions,
            PlatformOnlyCodes: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            ScopeCatalog:
            [
                Option("users.view", "User Management"),
                Option("crm.leads.view", "CRM"),
                Option("finance.receivables.view", "Finance"),
                Option("tenant_plans.view", "Entitlements"),
                Option("catalog-pricing.view-commercials.execute", "CatalogPricing"),
                Option("hrms.staff-members.view", "Hrms"),
                Option("branches.view", "OrganizationCore"),
                Option("sports-core.sports.view", "SportsCore"),
                Option("plugins_catalog.view", "Plugins"),
                Option("applistings.view", "Marketplace"),
                Option("futuremodule.secret.execute", "UnregisteredModule"),
            ]
        );

        var filtered = await AccountFeatureGateEvaluator.FilterCapabilitiesByFeaturesAsync(
            capability,
            tenantId,
            featureChecker,
            CancellationToken.None
        );

        Assert.Contains("users.view", filtered.EffectivePermissions);
        Assert.Contains("crm.leads.view", filtered.EffectivePermissions);
        Assert.Contains("finance.receivables.view", filtered.EffectivePermissions);
        Assert.Contains("tenant_plans.view", filtered.EffectivePermissions);

        Assert.DoesNotContain(
            "catalog-pricing.view-commercials.execute",
            filtered.EffectivePermissions
        );
        Assert.DoesNotContain("hrms.staff-members.view", filtered.EffectivePermissions);
        Assert.DoesNotContain("branches.view", filtered.EffectivePermissions);
        Assert.DoesNotContain("sports-core.sports.view", filtered.EffectivePermissions);
        Assert.DoesNotContain("plugins_catalog.view", filtered.EffectivePermissions);
        Assert.DoesNotContain("applistings.view", filtered.EffectivePermissions);
        Assert.DoesNotContain("futuremodule.secret.execute", filtered.EffectivePermissions);

        Assert.Equal(4, filtered.ScopeCatalog.Count);
        Assert.DoesNotContain(filtered.ScopeCatalog, s =>
            s.Code == "futuremodule.secret.execute" || s.Code == "hrms.staff-members.view"
        );
    }

    private void SetupTenantUser(Guid userId, Guid tenantId, string? editionName = null)
    {
        _ctx.CurrentUser.Id.Returns(userId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = tenantId,
            Tenant = editionName is null
                ? null
                : new Tenant
                {
                    Id = tenantId,
                    Name = "Neutral Corp",
                    EditionName = editionName,
                },
            IsSuperUser = true,
            Username = "tenant.owner",
            Email = "owner@club.org",
            PasswordHash = "hash",
        };
        _ctx.UserRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _ctx.SovereignRepo.GetResourceUsageCountsAsync(
                userId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new TenantResourceUsageCounts(3, 5, 2, 1));
        _ctx.SovereignRepo.GetPersonalAccessTokensAsync(userId, Arg.Any<CancellationToken>())
            .Returns([]);
    }

    private GetAccountPlanQueryHandler CreatePlanHandler() =>
        new(
            _ctx.CurrentUser,
            _ctx.UserRepo,
            _ctx.SovereignRepo,
            _ctx.Mapper,
            _ctx.Localizer,
            featureChecker: _featureChecker,
            quotaCounterService: _quotaCounter,
            credentialUsage: new TenantCredentialUsage(_ctx.CurrentUser, _keys, _tokens)
        );
}
