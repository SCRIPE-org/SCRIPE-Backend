using Core.Application.Abstractions;
using Identity.Application.Queries.Account;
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
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IQuotaCounterService _quotaCounter = Substitute.For<IQuotaCounterService>();

    [Fact]
    public async Task GetAccountPlan_TenantAdmin_ShouldUseCanonicalQuotaKeysAndNeverEmitFakeFallbacks()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupTenantAdmin(adminId, tenantId);

        _featureChecker
            .GetLimitAsync(tenantId, "Identity.Admins.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(0);
        _featureChecker
            .GetLimitAsync(tenantId, "Identity.Users.MaxPerTenant", Arg.Any<CancellationToken>())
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
            .GetQuotaStatusAsync(tenantId, QuotaResourceTypes.User, Arg.Any<CancellationToken>())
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

        Assert.DoesNotContain(
            quotas,
            q =>
                q.QuotaCode
                    is "Identity.MaxAdmins"
                        or "OrgCore.MaxBranches"
                        or "Identity.MaxRoles"
                        or "Identity.MaxPasskeysPerAdmin"
        );

        var adminsQuota = Assert.Single(quotas, q => q.QuotaCode == "Identity.Admins.MaxPerTenant");
        Assert.Equal(0, adminsQuota.Limit);
        Assert.False(adminsQuota.IsUnlimited);
        Assert.Equal("edition", adminsQuota.Source);

        var usersQuota = Assert.Single(quotas, q => q.QuotaCode == "Identity.Users.MaxPerTenant");
        Assert.Equal(250, usersQuota.Limit);
        Assert.Equal(43, usersQuota.CurrentUsage);

        var branchesQuota = Assert.Single(
            quotas,
            q => q.QuotaCode == "OrganizationCore.Branches.MaxPerTenant"
        );
        Assert.True(branchesQuota.IsUnlimited);
        Assert.Equal(-1, branchesQuota.Limit);
    }

    [Fact]
    public async Task GetAccountPlan_ShouldIncludeConditionalQuotasOnlyForEnabledModules()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupTenantAdmin(adminId, tenantId);

        // Disable Venue, CRM, Integrations
        _featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        var handler = CreatePlanHandler();

        var disabledPlan = await handler.Handle(new GetAccountPlanQuery(), CancellationToken.None);
        Assert.True(disabledPlan.IsSuccess);
        Assert.DoesNotContain(
            disabledPlan.Value.Quotas,
            q => q.QuotaCode.StartsWith("Venue.", StringComparison.Ordinal)
        );
        Assert.DoesNotContain(
            disabledPlan.Value.Quotas,
            q => q.QuotaCode.StartsWith("CRM.", StringComparison.Ordinal)
        );
        Assert.DoesNotContain(
            disabledPlan.Value.Quotas,
            q => q.QuotaCode.StartsWith("Academy.", StringComparison.Ordinal)
        );
        Assert.DoesNotContain(
            disabledPlan.Value.Quotas,
            q => q.QuotaCode == "Integrations.ApiKeys.MaxPerTenant"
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

        var enabledPlan = await handler.Handle(new GetAccountPlanQuery(), CancellationToken.None);
        Assert.True(enabledPlan.IsSuccess);
        Assert.Contains(
            enabledPlan.Value.Quotas,
            q => q.QuotaCode == "Integrations.ApiKeys.MaxPerTenant" && q.Limit == 5
        );
        Assert.Contains(
            enabledPlan.Value.Quotas,
            q => q.QuotaCode == "Venue.MaxFacilities" && q.Limit == 3
        );
        Assert.Contains(
            enabledPlan.Value.Quotas,
            q => q.QuotaCode == "Venue.MaxBookableResources" && q.Limit == 15
        );
        Assert.Contains(
            enabledPlan.Value.Quotas,
            q => q.QuotaCode == "Venue.MaxReservationsPerMonth" && q.Limit == 500
        );
        Assert.Contains(
            enabledPlan.Value.Quotas,
            q => q.QuotaCode == "CRM.MaxPipelines" && q.Limit == 2
        );
        Assert.Contains(
            enabledPlan.Value.Quotas,
            q => q.QuotaCode == "CRM.MaxLeads" && q.IsUnlimited
        );
        Assert.Contains(
            enabledPlan.Value.Quotas,
            q => q.QuotaCode == "Academy.MaxAthletes" && q.Limit == 250
        );
        Assert.Contains(
            enabledPlan.Value.Quotas,
            q => q.QuotaCode == "Academy.MaxPrograms" && q.Limit == 10
        );
        Assert.Contains(
            enabledPlan.Value.Quotas,
            q => q.QuotaCode == "Academy.MaxTrainingGroups" && q.Limit == 20
        );
    }

    [Fact]
    public async Task GetAccountPlan_Capabilities_ShouldOmitUnshippedModulesAndLockDisabledModules()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        SetupTenantAdmin(adminId, tenantId);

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
        Assert.Contains(
            caps,
            c =>
                c.ModuleName == "Academy"
                && c.AccessState == "LockedUpgradeRequired"
                && c.RequiredPermissionCode == "academy-programs.view"
        );
        Assert.Contains(
            caps,
            c => c.ModuleName == "Venue" && c.AccessState == "LockedUpgradeRequired"
        );
        Assert.Contains(
            caps,
            c => c.ModuleName == "Analytics" && c.AccessState == "AllowedAndActive"
        );
    }

    private void SetupTenantAdmin(Guid adminId, Guid tenantId)
    {
        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            IsSuperAdmin = true,
            Username = "tenant.owner",
            Email = "owner@club.org",
            PasswordHash = "hash",
        };
        _ctx.AdminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.SovereignRepo.GetResourceUsageCountsAsync(
                adminId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new TenantResourceUsageCounts(3, 5, 2, 1));
        _ctx.SovereignRepo.GetPersonalAccessTokensAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([]);
    }

    private GetAccountPlanQueryHandler CreatePlanHandler() =>
        new(
            _ctx.CurrentUser,
            _ctx.AdminRepo,
            _ctx.SovereignRepo,
            _ctx.Mapper,
            _ctx.Localizer,
            featureChecker: _featureChecker,
            quotaCounterService: _quotaCounter
        );
}
