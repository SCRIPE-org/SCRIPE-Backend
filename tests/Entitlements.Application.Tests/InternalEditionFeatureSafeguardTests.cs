using System.Text.RegularExpressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Database;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Seeding;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed partial class InternalEditionFeatureSafeguardTests
{
    [GeneratedRegex(
        @"new\(\s*(?:""([^""]+)""|CustomFieldsCutoverFlags\.FlagNameFor\(""([^""]+)""\))\s*,[\s\S]*?""(Boolean|Numeric|String)""\s*,",
        RegexOptions.Compiled
    )]
    private static partial Regex ProviderFeatureEntryRegex();

    private static Dictionary<string, Feature> BuildAllProviderFeatureCatalog()
    {
        var repoRoot = RepoSourceLocator.FindRepoRoot();
        var modulesDir = Path.Combine(repoRoot, "src", "Modules");
        var providerFiles = Directory
            .GetFiles(modulesDir, "*FeatureProvider*.cs", SearchOption.AllDirectories)
            .Where(f =>
                !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
            )
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var features = new Dictionary<string, Feature>(StringComparer.OrdinalIgnoreCase);
        var regex = ProviderFeatureEntryRegex();

        foreach (var file in providerFiles)
        {
            var source = File.ReadAllText(file);
            foreach (Match match in regex.Matches(source))
            {
                var key = match.Groups[1].Success
                    ? match.Groups[1].Value
                    : $"CustomFields.Cutover.{match.Groups[2].Value}";

                var valueType = match.Groups[3].Value switch
                {
                    "Numeric" => FeatureValueType.Numeric,
                    "String" => FeatureValueType.Text,
                    _ => FeatureValueType.Boolean,
                };

                var dot = key.IndexOf('.');
                var module = dot > 0 ? key[..dot] : key;

                features[key] = new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = key,
                    DisplayNameEn = key,
                    DisplayNameAr = key,
                    Module = module,
                    ValueType = valueType,
                    DefaultValue = valueType switch
                    {
                        FeatureValueType.Numeric => "0",
                        FeatureValueType.Text => "",
                        _ => "false",
                    },
                    IsSystem = true,
                    IsActive = true,
                };
            }
        }

        return features;
    }

    [Fact]
    public void InternalSovereignFeatureMatrix_CoversAll190Features_PreservesSafeguards_AndIsolatesPlatformDeferredFlags()
    {
        var allFeatures = BuildAllProviderFeatureCatalog();
        allFeatures.Count.Should().BeGreaterThanOrEqualTo(190);

        var result = EditionSeeder.GetInternalSovereignFeatureValues(allFeatures);

        result.Count.Should().Be(allFeatures.Count);

        var idToName = allFeatures.Values.ToDictionary(f => f.Id, f => f.Name);
        var byKey = result.ToDictionary(ef => idToName[ef.FeatureId], ef => ef.Value);

        // 1. Hardened non-quota operational safeguards (NEVER -1)
        byKey["Identity.PasswordPolicy.MinLength"].Should().Be("12");
        byKey["Identity.Login.MaxAttempts"].Should().Be("3");
        byKey["Identity.Session.TimeoutMinutes"].Should().Be("120");
        byKey["Identity.Audit.RetentionDays"].Should().Be("365");
        byKey["Compliance.Dsr.SlaHours"].Should().Be("72");
        byKey["Media.MaxFileSizeMB"].Should().Be("500");
        byKey["Media.AllowedTypes"].Should().Be("*/*");
        byKey["Identity.AdminPoolMode"].Should().Be("shared");
        byKey["Tenancy.MaxDepth"].Should().Be("10");
        byKey["Identity.Require2FA"].Should().Be("false");
        byKey["Identity.2FA.Enabled"].Should().Be("true");

        // 2. Unlimited pools & capacity quotas (-1)
        string[] unlimitedQuotas =
        [
            "Identity.Admins.MaxPerTenant",
            "Identity.Users.MaxPerTenant",
            "Identity.Roles.MaxPerTenant",
            "Identity.UserGroups.MaxPerTenant",
            "Identity.TotalAdminPool",
            "Identity.TotalTenantPool",
            "Identity.Session.MaxConcurrent",
            "Identity.IdentityProviders.MaxPerTenant",
            "Identity.OAuthApps.MaxPerTenant",
            "Identity.Notifications.MaxPerDay",
            "Identity.DashboardBuilder.MaxLayouts",
            "Identity.DashboardBuilder.Presets.MaxSaved",
            "Tenancy.MaxDirectChildren",
            "Tenancy.MaxCustomDomains",
            "Communication.EmailTemplates.MaxPerTenant",
            "Communication.ManualEmails.MaxPerDay",
            "Integrations.Webhooks.MaxPerTenant",
            "Integrations.ApiKeys.MaxPerTenant",
            "Hrms.Staff.MaxPerTenant",
            "OrganizationCore.Branches.MaxPerTenant",
            "OrganizationCore.Departments.MaxPerTenant",
            "OrganizationCore.Teams.MaxPerTenant",
            "PartyKernel.Parties.MaxPerTenant",
            "CustomFields.Fields.MaxPerTenant",
            "WorkManagement.Tasks.MaxPerTenant",
            "Analytics.Dashboards.MaxPerTenant",
            "CRM.MaxPipelines",
            "CRM.MaxLeads",
            "CRM.MaxOpportunities",
            "Venue.MaxFacilities",
            "Venue.MaxBookableResources",
            "Venue.MaxReservationsPerMonth",
            "Venue.MaxActiveHolds",
            "Venue.MaxBookingDaysInAdvance",
            "Media.MaxStorageMB",
            "Compliance.Dsr.MaxActivePerTenant",
            "Compliance.Reports.MaxPerMonth",
            "Compliance.Regulations.MaxPerTenant",
            "Entitlements.TenantPlans.MaxPerTenant",
            "Entitlements.UserSubscriptions.MaxPerTenant",
        ];

        foreach (var quotaKey in unlimitedQuotas)
        {
            byKey.Should().ContainKey(quotaKey);
            byKey[quotaKey].Should().Be("-1", $"capacity quota {quotaKey} must be unlimited (-1)");
        }

        // 3. Platform-only Entitlements flags disabled ("false")
        string[] platformOnlyEntitlements =
        [
            "Entitlements.Enabled",
            "Entitlements.Editions.Enabled",
            "Entitlements.Features.Enabled",
            "Entitlements.Bundles.Enabled",
            "Entitlements.Subscriptions.Enabled",
            "Entitlements.TenantOverrides.Enabled",
            "Entitlements.Billing.Enabled",
            "Entitlements.Billing.Export.Enabled",
            "Entitlements.StripeConnect.Enabled",
            "Entitlements.Commissions.Enabled",
            "Entitlements.Analytics.Enabled",
            "Entitlements.OnboardingEngine.Enabled",
        ];

        foreach (var platformFlag in platformOnlyEntitlements)
        {
            byKey.Should().ContainKey(platformFlag);
            byKey[platformFlag]
                .Should()
                .Be(
                    "false",
                    $"platform-only flag {platformFlag} must be disabled on internal tenant"
                );
        }

        // 4. Tier-2 tenant self-service Entitlements enabled
        byKey["Entitlements.TenantPlans.Enabled"].Should().Be("true");
        byKey["Entitlements.UserSubscriptions.Enabled"].Should().Be("true");
        byKey["Entitlements.TenantStripeConnect.Enabled"].Should().Be("true");
        byKey["Entitlements.TenantGateways.Enabled"].Should().Be("true");

        // 5. Deferred, unshipped, and canary flags disabled ("false" / "0")
        foreach (
            var kvp in byKey.Where(k =>
                k.Key.StartsWith("Marketplace.", StringComparison.Ordinal)
                || k.Key.StartsWith("Plugins.", StringComparison.Ordinal)
                || k.Key.StartsWith("Academy.", StringComparison.Ordinal)
                || k.Key.StartsWith("FootballIntelligence.", StringComparison.Ordinal)
            )
        )
        {
            var feature = allFeatures[kvp.Key];
            var expected = feature.ValueType == FeatureValueType.Numeric ? "0" : "false";
            kvp.Value.Should().Be(expected, $"deferred/unshipped key {kvp.Key} must be disabled");
        }

        byKey["CustomFields.Cutover.communication.message-template"].Should().Be("false");

        // 6. Active tenant operations enabled
        string[] activeOperationFlags =
        [
            "CRM.Enabled",
            "CRM.Pipelines.Custom",
            "CRM.ManagerGrants.Enabled",
            "CRM.Activities.Enabled",
            "CRM.DataImport",
            "Venue.Enabled",
            "Venue.AdvancedPricing.Enabled",
            "Venue.OnlinePayments.Enabled",
            "Venue.SplitBilling.Enabled",
            "Venue.CustomForms.Enabled",
            "Venue.GuestExperience.Enabled",
            "CatalogPricing.Enabled",
            "CatalogPricing.DynamicRules.Enabled",
            "CatalogPricing.TaxesDiscounts.Enabled",
            "Finance.Enabled",
            "Finance.OnlineGateways.Enabled",
            "Hrms.Access",
            "Hrms.Enabled",
            "OrganizationCore.Access",
            "OrganizationCore.Enabled",
            "PartyKernel.Access",
            "PartyKernel.Enabled",
            "PartyKernel.DataImport",
            "CustomFields.Access",
            "CustomFields.Enabled",
            "WorkManagement.Access",
            "WorkManagement.Enabled",
            "Analytics.Access",
            "Analytics.Enabled",
            "Integrations.Access",
            "Integrations.Enabled",
            "Integrations.Webhooks.Enabled",
            "Integrations.ApiKeys.Enabled",
            "Communication.Enabled",
            "Communication.EmailTemplates.Enabled",
            "Communication.ManualEmails.Enabled",
            "Communication.BulkEmails.Enabled",
            "Communication.Notifications.Enabled",
            "Media.Enabled",
            "Media.ImageProcessing.Enabled",
            "Compliance.Enabled",
            "Compliance.ConsentManagement.Enabled",
            "Compliance.Dsr.Enabled",
            "Compliance.Retention.Enabled",
            "Compliance.DataInventory.Enabled",
            "Compliance.Reports.Enabled",
            "Compliance.AutoDsrExecution.Enabled",
            "Compliance.ConsentExpiry.Enabled",
            "Compliance.AuditTrail.Enabled",
            "Compliance.DataRetention.Enabled",
            "Compliance.DataSubjectRequests.Enabled",
            "DataTransfer.Access",
            "DataTransfer.Import",
            "DataTransfer.Export",
            "DataTransfer.MultiSheetMigration",
            "Identity.BulkProvisioning",
            "Tenancy.Enabled",
            "Tenancy.RetailerEditions",
            "Tenancy.Settings.Enabled",
            "Tenancy.Management.Enabled",
            "Tenancy.PermissionCustomize.Enabled",
            "Tenancy.Logo.Enabled",
            "Tenancy.Branding.Enabled",
            "Tenancy.CustomDomain.Enabled",
        ];

        foreach (var activeFlag in activeOperationFlags)
        {
            byKey.Should().ContainKey(activeFlag);
            byKey[activeFlag]
                .Should()
                .Be("true", $"active operation flag {activeFlag} must be true");
        }
    }

    [Fact]
    public async Task ScripeInternalSubscriptionSeeder_CreatesLifetimeActiveEgpSubscriptionIdempotently_AndProvisionsQuotaAndInvalidatesCache()
    {
        var connStr = $"Data Source=file:sub-seed-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connStr)
            .Options;

        await using (var setupDb = CreateDb(options))
        {
            await setupDb.Database.EnsureCreatedAsync();

            var features = BuildAllProviderFeatureCatalog();
            await setupDb.Features.AddRangeAsync(features.Values);

            var editionId = Guid.NewGuid();
            var editionFeatures = EditionSeeder.GetInternalSovereignFeatureValues(features);
            foreach (var ef in editionFeatures)
            {
                ef.EditionId = editionId;
            }

            await setupDb.Editions.AddAsync(
                new Edition
                {
                    Id = editionId,
                    Name = InternalTenantConstants.ScripeInternalEditionName,
                    DisplayNameEn = "SCRIPE Internal",
                    DisplayNameAr = "اشتراك سكرايب الداخلي",
                    IsSystem = true,
                    Scope = EditionScope.Internal,
                    TierLevel = 99,
                    MaxActiveSubscriptions = 1,
                    AllowMonthly = false,
                    AllowYearly = false,
                    AllowLifetime = false,
                    AllowTrial = false,
                    IsSelfServiceEnabled = false,
                    IsContactSalesOnly = false,
                    FallbackEditionId = null,
                    Features = editionFeatures,
                }
            );
            await setupDb.SaveChangesAsync();
        }

        var quotaProvisioner = Substitute.For<IQuotaCounterProvisioner>();
        var featureCache = Substitute.For<IFeatureCache>();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByIdAsync(InternalTenantConstants.ScripeTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    InternalTenantConstants.ScripeTenantId,
                    InternalTenantConstants.ScripeTenantName,
                    InternalTenantConstants.ScripeTenantCode,
                    IsInternal: true,
                    CountryCode: InternalTenantConstants.ScripeCountryCode
                )
            );

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<EntitlementsDbContext>(_ => CreateDb(options));
        services.AddSingleton(quotaProvisioner);
        services.AddSingleton(featureCache);
        services.AddSingleton(tenantResolver);
        await using var sp = services.BuildServiceProvider();

        // First seed run
        await ScripeInternalSubscriptionSeeder.SeedAsync(sp);

        Guid originalId;
        DateTime originalStartDate;
        DateTime originalCreatedAt;

        await using (var verifyDb = CreateDb(options))
        {
            var subs = await verifyDb
                .TenantSubscriptions.IgnoreQueryFilters()
                .Where(s => s.TenantId == InternalTenantConstants.ScripeTenantId && !s.IsDeleted)
                .ToListAsync();

            subs.Should().ContainSingle();
            var sub = subs[0];
            sub.Type.Should().Be(SubscriptionType.Lifetime);
            sub.Status.Should().Be(SubscriptionStatus.Active);
            sub.IsActive.Should().BeTrue();
            sub.EndDate.Should().BeNull();
            sub.Currency.Should().Be(Currency.EGP);
            sub.BaseAmount.Should().Be(0m);
            sub.TotalAmount.Should().Be(0m);
            sub.TotalAmountUsd.Should().Be(0m);
            sub.ExpiryBehavior.Should().Be(ExpiryBehavior.Fallback);

            originalId = sub.Id;
            originalStartDate = sub.StartDate;
            originalCreatedAt = sub.CreatedAt;
        }

        await quotaProvisioner
            .Received(1)
            .ProvisionAsync(
                InternalTenantConstants.ScripeTenantId,
                Arg.Is<Dictionary<string, string>>(d =>
                    d["Identity.Admins.MaxPerTenant"] == "-1"
                    && d["Identity.TotalAdminPool"] == "-1"
                    && d["CRM.MaxLeads"] == "-1"
                    && d["Media.MaxFileSizeMB"] == "500"
                    && d["Entitlements.Enabled"] == "false"
                ),
                null,
                Arg.Any<CancellationToken>()
            );

        featureCache.Received(1).InvalidateTenant(InternalTenantConstants.ScripeTenantId);

        // Second seed run — must remain idempotent without duplicates or overwriting original row
        await ScripeInternalSubscriptionSeeder.SeedAsync(sp);

        await using (var verifySecondDb = CreateDb(options))
        {
            var subs = await verifySecondDb
                .TenantSubscriptions.IgnoreQueryFilters()
                .Where(s => s.TenantId == InternalTenantConstants.ScripeTenantId && !s.IsDeleted)
                .ToListAsync();

            subs.Should().ContainSingle();
            subs[0].Id.Should().Be(originalId);
            subs[0].StartDate.Should().Be(originalStartDate);
            subs[0].CreatedAt.Should().Be(originalCreatedAt);
        }
    }

    [Fact]
    public async Task ScripeInternalSubscriptionSeeder_WhenEditionMissing_ReturnsGracefullyWithoutCreatingSubscription()
    {
        var connStr =
            $"Data Source=file:sub-missing-ed-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connStr)
            .Options;

        await using (var setupDb = CreateDb(options))
        {
            await setupDb.Database.EnsureCreatedAsync();
        }

        var quotaProvisioner = Substitute.For<IQuotaCounterProvisioner>();
        var featureCache = Substitute.For<IFeatureCache>();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<EntitlementsDbContext>(_ => CreateDb(options));
        services.AddSingleton(quotaProvisioner);
        services.AddSingleton(featureCache);
        await using var sp = services.BuildServiceProvider();

        await ScripeInternalSubscriptionSeeder.SeedAsync(sp);

        await using var verifyDb = CreateDb(options);
        var count = await verifyDb.TenantSubscriptions.IgnoreQueryFilters().CountAsync();
        count.Should().Be(0);
        await quotaProvisioner
            .DidNotReceiveWithAnyArgs()
            .ProvisionAsync(default, default!, default, default);
        featureCache.DidNotReceiveWithAnyArgs().InvalidateTenant(default);
    }

    private static PostgreSqlEntitlementsDbContext CreateDb(
        DbContextOptions<PostgreSqlEntitlementsDbContext> options
    ) =>
        new(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            Substitute.For<ICurrentUser>()
        );
}
