using System.Text.RegularExpressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Database;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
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
    public void InternalSovereignFeatureMatrix_CoversAllProviderFeatures_PreservesSafeguards_AndIsolatesPlatformDeferredFlags()
    {
        var allFeatures = BuildAllProviderFeatureCatalog();
        // Floor guard against silent provider loss. Lowered from 190 when the retired
        // DashboardBuilder, MenuCustomization and ThemeMarketplace flags were removed (SCRIPE-834).
        allFeatures.Count.Should().BeGreaterThanOrEqualTo(178);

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
        byKey["Identity.UserPoolMode"].Should().Be("shared");
        byKey["Tenancy.MaxDepth"].Should().Be("10");
        byKey["Identity.Require2FA"].Should().Be("false");
        byKey["Identity.2FA.Enabled"].Should().Be("true");

        // 2. Unlimited pools & capacity quotas (-1)
        string[] unlimitedQuotas =
        [
            "Identity.Users.MaxPerTenant",
            "Identity.CustomerAccounts.MaxPerTenant",
            "Identity.Roles.MaxPerTenant",
            "Identity.UserGroups.MaxPerTenant",
            "Identity.TotalUserPool",
            "Identity.TotalTenantPool",
            "Identity.Session.MaxConcurrent",
            "Identity.IdentityProviders.MaxPerTenant",
            "Identity.OAuthApps.MaxPerTenant",
            "Identity.Notifications.MaxPerDay",
            "Tenancy.MaxDirectChildren",
            "Tenancy.MaxCustomDomains",
            "Tenancy.MaxRetailEditions",
            "Communication.EmailTemplates.MaxPerTenant",
            "Communication.ManualEmails.MaxPerDay",
            "Integrations.Webhooks.MaxPerTenant",
            "Integrations.ApiKeys.MaxPerTenant",
            "Hrms.Staff.MaxPerTenant",
            "OrganizationCore.Branches.MaxPerTenant",
            "OrganizationCore.Departments.MaxPerTenant",
            "OrganizationCore.Teams.MaxPerTenant",
            "Contacts.Contacts.MaxPerTenant",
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
            "Academy.MaxAthletes",
            "Academy.MaxPrograms",
            "Academy.MaxTrainingGroups",
            "Academy.MaxAthletes",
            "Academy.MaxPrograms",
            "Academy.MaxTrainingGroups",
            "Media.MaxStorageMB",
            "Compliance.Dsr.MaxActivePerTenant",
            "Compliance.Reports.MaxPerMonth",
            "Compliance.Regulations.MaxPerTenant",
            "Entitlements.TenantPlans.MaxPerTenant",
            "Entitlements.CustomerAccountSubscriptions.MaxPerTenant",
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
        byKey["Entitlements.CustomerAccountSubscriptions.Enabled"].Should().Be("true");
        byKey["Entitlements.TenantStripeConnect.Enabled"].Should().Be("true");
        byKey["Entitlements.TenantGateways.Enabled"].Should().Be("true");

        // 5. Deferred, unshipped, and canary flags disabled ("false" / "0")
        foreach (
            var kvp in byKey.Where(k =>
                k.Key.StartsWith("Marketplace.", StringComparison.Ordinal)
                || k.Key.StartsWith("Plugins.", StringComparison.Ordinal)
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
            "Academy.Enabled",
            "SportsCore.Enabled",
            "CatalogPricing.Enabled",
            "CatalogPricing.DynamicRules.Enabled",
            "CatalogPricing.TaxesDiscounts.Enabled",
            "Finance.Enabled",
            "Finance.OnlineGateways.Enabled",
            "Hrms.Access",
            "Hrms.Enabled",
            "OrganizationCore.Access",
            "OrganizationCore.Enabled",
            "Contacts.Access",
            "Contacts.Enabled",
            "Contacts.DataImport",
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

        var scripeTenantId = Guid.NewGuid();
        var scripeInfo = new TenantBasicInfo(
            scripeTenantId,
            InternalTenantConstants.ScripeTenantName,
            InternalTenantConstants.ScripeTenantCode,
            IsInternal: true,
            CountryCode: InternalTenantConstants.ScripeCountryCode
        );
        var quotaProvisioner = Substitute.For<IQuotaCounterProvisioner>();
        var featureCache = Substitute.For<IFeatureCache>();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByCodeAsync(InternalTenantConstants.ScripeTenantCode, Arg.Any<CancellationToken>())
            .Returns(scripeInfo);
        tenantResolver
            .GetByIdAsync(scripeTenantId, Arg.Any<CancellationToken>())
            .Returns(scripeInfo);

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
                .Where(s => s.TenantId == scripeTenantId && !s.IsDeleted)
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
            sub.PaymentGateway.Should().Be(PaymentGatewayType.Manual);

            originalId = sub.Id;
            originalStartDate = sub.StartDate;
            originalCreatedAt = sub.CreatedAt;
        }

        await quotaProvisioner
            .Received(1)
            .ProvisionAsync(
                scripeTenantId,
                Arg.Is<Dictionary<string, string>>(d =>
                    d["Identity.Users.MaxPerTenant"] == "-1"
                    && d["Identity.TotalUserPool"] == "-1"
                    && d["CRM.MaxLeads"] == "-1"
                    && d["Media.MaxFileSizeMB"] == "500"
                    && d["Entitlements.Enabled"] == "false"
                ),
                null,
                Arg.Any<CancellationToken>()
            );

        featureCache.Received(1).InvalidateTenant(scripeTenantId);

        // Second seed run — must remain idempotent without duplicates or overwriting original row
        await ScripeInternalSubscriptionSeeder.SeedAsync(sp);

        await using (var verifySecondDb = CreateDb(options))
        {
            var subs = await verifySecondDb
                .TenantSubscriptions.IgnoreQueryFilters()
                .Where(s => s.TenantId == scripeTenantId && !s.IsDeleted)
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

    [Fact]
    public async Task ScripeInternalSubscriptionSeeder_ReconcilesDriftedFieldsIncludingPaymentGateway_AndSoftDeletesDuplicateNonAddOnRows()
    {
        var connStr = $"Data Source=file:sub-drift-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connStr)
            .Options;

        Guid internalEditionId;
        Guid primarySubId;
        Guid duplicateSubId;
        var scripeTenantId = Guid.NewGuid();
        var scripeInfo = new TenantBasicInfo(
            scripeTenantId,
            InternalTenantConstants.ScripeTenantName,
            InternalTenantConstants.ScripeTenantCode,
            IsInternal: true,
            CountryCode: InternalTenantConstants.ScripeCountryCode
        );

        await using (var setupDb = CreateDb(options))
        {
            await setupDb.Database.EnsureCreatedAsync();

            var features = BuildAllProviderFeatureCatalog();
            await setupDb.Features.AddRangeAsync(features.Values);

            internalEditionId = Guid.NewGuid();
            var editionFeatures = EditionSeeder.GetInternalSovereignFeatureValues(features);
            foreach (var ef in editionFeatures)
            {
                ef.EditionId = internalEditionId;
            }

            await setupDb.Editions.AddAsync(
                new Edition
                {
                    Id = internalEditionId,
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

            // Seed a primary row whose ONLY drift is PaymentGateway == Stripe, plus an older duplicate row.
            primarySubId = Guid.NewGuid();
            duplicateSubId = Guid.NewGuid();

            await setupDb.TenantSubscriptions.AddRangeAsync(
                new TenantSubscription
                {
                    Id = primarySubId,
                    TenantId = scripeTenantId,
                    EditionId = internalEditionId,
                    Type = SubscriptionType.Lifetime,
                    Status = SubscriptionStatus.Active,
                    IsActive = true,
                    StartDate = DateTime.UtcNow.AddDays(-1),
                    EndDate = null,
                    ExpiryBehavior = ExpiryBehavior.Fallback,
                    Currency = Currency.EGP,
                    BaseAmount = 0m,
                    TotalAmount = 0m,
                    TotalAmountUsd = 0m,
                    PaymentGateway = PaymentGatewayType.Stripe,
                    CreatedAt = DateTime.UtcNow.AddDays(-1),
                },
                new TenantSubscription
                {
                    Id = duplicateSubId,
                    TenantId = scripeTenantId,
                    EditionId = internalEditionId,
                    Type = SubscriptionType.Monthly,
                    Status = SubscriptionStatus.Suspended,
                    IsActive = false,
                    StartDate = DateTime.UtcNow.AddDays(-10),
                    EndDate = DateTime.UtcNow.AddDays(-2),
                    ExpiryBehavior = ExpiryBehavior.Suspend,
                    Currency = Currency.USD,
                    BaseAmount = 99m,
                    TotalAmount = 99m,
                    TotalAmountUsd = 99m,
                    PaymentGateway = PaymentGatewayType.Stripe,
                    CreatedAt = DateTime.UtcNow.AddDays(-10),
                }
            );

            await setupDb.SaveChangesAsync();
        }

        var quotaProvisioner = Substitute.For<IQuotaCounterProvisioner>();
        var featureCache = Substitute.For<IFeatureCache>();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByCodeAsync(InternalTenantConstants.ScripeTenantCode, Arg.Any<CancellationToken>())
            .Returns(scripeInfo);
        tenantResolver
            .GetByIdAsync(scripeTenantId, Arg.Any<CancellationToken>())
            .Returns(scripeInfo);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<EntitlementsDbContext>(_ => CreateDb(options));
        services.AddSingleton(quotaProvisioner);
        services.AddSingleton(featureCache);
        services.AddSingleton(tenantResolver);
        await using var sp = services.BuildServiceProvider();

        await ScripeInternalSubscriptionSeeder.SeedAsync(sp);

        await using (var verifyDb = CreateDb(options))
        {
            var activeSubs = await verifyDb
                .TenantSubscriptions.IgnoreQueryFilters()
                .Where(s => s.TenantId == scripeTenantId && !s.IsDeleted)
                .ToListAsync();

            activeSubs.Should().ContainSingle();
            var reconciled = activeSubs[0];
            reconciled.Id.Should().Be(primarySubId);
            reconciled.PaymentGateway.Should().Be(PaymentGatewayType.Manual);
            reconciled.Type.Should().Be(SubscriptionType.Lifetime);
            reconciled.Status.Should().Be(SubscriptionStatus.Active);
            reconciled.IsActive.Should().BeTrue();
            reconciled.EndDate.Should().BeNull();
            reconciled.Currency.Should().Be(Currency.EGP);
            reconciled.BaseAmount.Should().Be(0m);
            reconciled.TotalAmount.Should().Be(0m);
            reconciled.TotalAmountUsd.Should().Be(0m);
            reconciled.ExpiryBehavior.Should().Be(ExpiryBehavior.Fallback);

            var duplicate = await verifyDb
                .TenantSubscriptions.IgnoreQueryFilters()
                .FirstAsync(s => s.Id == duplicateSubId);
            duplicate.IsDeleted.Should().BeTrue();
            duplicate.IsActive.Should().BeFalse();
            duplicate.DeletedAt.Should().NotBeNull();
        }

        // Now mutate all reconcilable fields on the surviving primary row and verify full repair.
        await using (var mutateDb = CreateDb(options))
        {
            var sub = await mutateDb
                .TenantSubscriptions.IgnoreQueryFilters()
                .FirstAsync(s => s.Id == primarySubId);
            sub.Type = SubscriptionType.Monthly;
            sub.Status = SubscriptionStatus.Suspended;
            sub.IsActive = false;
            sub.EndDate = DateTime.UtcNow.AddDays(5);
            sub.ExpiryBehavior = ExpiryBehavior.Suspend;
            sub.Currency = Currency.USD;
            sub.BaseAmount = 149m;
            sub.TotalAmount = 149m;
            sub.TotalAmountUsd = 149m;
            sub.PaymentGateway = PaymentGatewayType.Stripe;
            await mutateDb.SaveChangesAsync();
        }

        await ScripeInternalSubscriptionSeeder.SeedAsync(sp);

        await using (var verifyRepairedSubDb = CreateDb(options))
        {
            var repaired = await verifyRepairedSubDb
                .TenantSubscriptions.IgnoreQueryFilters()
                .FirstAsync(s => s.Id == primarySubId);

            repaired.Type.Should().Be(SubscriptionType.Lifetime);
            repaired.Status.Should().Be(SubscriptionStatus.Active);
            repaired.IsActive.Should().BeTrue();
            repaired.EndDate.Should().BeNull();
            repaired.ExpiryBehavior.Should().Be(ExpiryBehavior.Fallback);
            repaired.Currency.Should().Be(Currency.EGP);
            repaired.BaseAmount.Should().Be(0m);
            repaired.TotalAmount.Should().Be(0m);
            repaired.TotalAmountUsd.Should().Be(0m);
            repaired.PaymentGateway.Should().Be(PaymentGatewayType.Manual);
        }
    }

    [Fact]
    public async Task EditionSeeder_SeedAsync_CreatesScripeInternalEditionWithMetadata_AndRepairsDriftedFieldsOnRefresh()
    {
        var connStr = $"Data Source=file:ed-seed-{Guid.NewGuid():N}?mode=memory&cache=shared";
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
            await setupDb.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<EntitlementsDbContext>(_ => CreateDb(options));
        services.AddScoped<IEntitlementsUnitOfWork, EntitlementsUnitOfWork>();
        services.AddScoped<IEditionRepository, EditionRepository>();
        services.AddScoped<IFeatureRepository, FeatureRepository>();
        services.AddScoped<IEditionPriceRepository, EditionPriceRepository>();
        services.AddScoped<IEditionCategoryRepository, EditionCategoryRepository>();
        await using var sp = services.BuildServiceProvider();

        // 1. Initial seed creation
        await EditionSeeder.SeedAsync(sp);

        await using (var verifyDb = CreateDb(options))
        {
            var internalEdition = await verifyDb
                .Editions.AsNoTracking()
                .FirstOrDefaultAsync(e =>
                    e.Name == InternalTenantConstants.ScripeInternalEditionName && !e.IsDeleted
                );

            internalEdition.Should().NotBeNull();
            internalEdition!.Scope.Should().Be(EditionScope.Internal);
            internalEdition.IsSystem.Should().BeTrue();
            internalEdition.EditionCategoryId.Should().BeNull();
            internalEdition.FallbackEditionId.Should().BeNull();
            internalEdition.TierLevel.Should().Be(99);
            internalEdition.MaxActiveSubscriptions.Should().Be(1);
            internalEdition.AllowMonthly.Should().BeFalse();
            internalEdition.AllowYearly.Should().BeFalse();
            internalEdition.AllowLifetime.Should().BeFalse();
            internalEdition.AllowTrial.Should().BeFalse();
            internalEdition.IsSelfServiceEnabled.Should().BeFalse();
            internalEdition.IsContactSalesOnly.Should().BeFalse();
            internalEdition.IsRetired.Should().BeFalse();
        }

        // 2. Mutate billing, category, fallback, scope, and tier fields directly in DB
        await using (var corruptDb = CreateDb(options))
        {
            var sportsCategory = await corruptDb.EditionCategories.FirstAsync(c =>
                c.Name == "sports"
            );
            var starter = await corruptDb.Editions.FirstAsync(e => e.Name == "sports-starter");
            var internalEdition = await corruptDb.Editions.FirstAsync(e =>
                e.Name == InternalTenantConstants.ScripeInternalEditionName
            );

            internalEdition.Scope = EditionScope.Commercial;
            internalEdition.EditionCategoryId = sportsCategory.Id;
            internalEdition.FallbackEditionId = starter.Id;
            internalEdition.TierLevel = 2;
            internalEdition.MaxActiveSubscriptions = -1;
            internalEdition.AllowMonthly = true;
            internalEdition.AllowYearly = true;
            internalEdition.AllowLifetime = true;
            internalEdition.AllowTrial = true;
            internalEdition.IsSelfServiceEnabled = true;
            internalEdition.IsContactSalesOnly = true;

            await corruptDb.SaveChangesAsync();
        }

        // 3. Re-seed refresh path must repair all drifted fields
        await EditionSeeder.SeedAsync(sp);

        await using (var verifyRepairedDb = CreateDb(options))
        {
            var internalEdition = await verifyRepairedDb
                .Editions.AsNoTracking()
                .FirstAsync(e =>
                    e.Name == InternalTenantConstants.ScripeInternalEditionName && !e.IsDeleted
                );

            internalEdition.Scope.Should().Be(EditionScope.Internal);
            internalEdition.IsSystem.Should().BeTrue();
            internalEdition.EditionCategoryId.Should().BeNull();
            internalEdition.FallbackEditionId.Should().BeNull();
            internalEdition.TierLevel.Should().Be(99);
            internalEdition.MaxActiveSubscriptions.Should().Be(1);
            internalEdition.AllowMonthly.Should().BeFalse();
            internalEdition.AllowYearly.Should().BeFalse();
            internalEdition.AllowLifetime.Should().BeFalse();
            internalEdition.AllowTrial.Should().BeFalse();
            internalEdition.IsSelfServiceEnabled.Should().BeFalse();
            internalEdition.IsContactSalesOnly.Should().BeFalse();
            internalEdition.IsRetired.Should().BeFalse();
        }
    }

    [Fact]
    public async Task EditionSeeder_SeedAsync_SeedsNeutralEnterpriseAndSportsEditionsIdempotently()
    {
        var connStr = $"Data Source=file:ed-neutral-{Guid.NewGuid():N}?mode=memory&cache=shared";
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
            await setupDb.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<EntitlementsDbContext>(_ => CreateDb(options));
        services.AddScoped<IEntitlementsUnitOfWork, EntitlementsUnitOfWork>();
        services.AddScoped<IEditionRepository, EditionRepository>();
        services.AddScoped<IFeatureRepository, FeatureRepository>();
        services.AddScoped<IEditionPriceRepository, EditionPriceRepository>();
        services.AddScoped<IEditionCategoryRepository, EditionCategoryRepository>();
        await using var sp = services.BuildServiceProvider();

        // Double-seed to verify idempotency and preservation of sports editions
        await EditionSeeder.SeedAsync(sp);
        await EditionSeeder.SeedAsync(sp);

        await using var verifyDb = CreateDb(options);
        var categories = await verifyDb
            .EditionCategories.AsNoTracking()
            .Where(c => !c.IsDeleted)
            .ToListAsync();
        categories
            .Select(c => c.Name)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .Should()
            .BeEquivalentTo(["general", "sports"]);

        var editions = await verifyDb
            .Editions.AsNoTracking()
            .Include(e => e.EditionCategory)
            .Include(e => e.Prices)
            .Include(e => e.Features)
                .ThenInclude(ef => ef.Feature)
            .Where(e => !e.IsDeleted)
            .ToListAsync();

        editions
            .Select(e => e.Name)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .Should()
            .BeEquivalentTo([
                "enterprise-commerce",
                "enterprise-core",
                InternalTenantConstants.ScripeInternalEditionName,
                "sports-enterprise",
                "sports-pro",
                "sports-starter",
                "sports-ultra",
            ]);

        var eCore = editions.Single(e => e.Name == "enterprise-core");
        eCore.EditionCategory?.Name.Should().Be("general");
        eCore.IsContactSalesOnly.Should().BeTrue();
        eCore.IsSelfServiceEnabled.Should().BeFalse();
        eCore.AllowMonthly.Should().BeFalse();
        eCore.AllowYearly.Should().BeFalse();
        eCore.AllowLifetime.Should().BeFalse();
        eCore.AllowTrial.Should().BeFalse();
        eCore.RecommendationLabels.Should().BeNull();
        eCore.Prices.Should().BeEmpty();
        eCore.Features.First(f => f.Feature.Name == "CRM.Enabled").Value.Should().Be("true");
        eCore.Features.First(f => f.Feature.Name == "Venue.Enabled").Value.Should().Be("false");
        eCore
            .Features.First(f => f.Feature.Name == "SportsCore.Enabled")
            .Value.Should()
            .Be("false");
        eCore.Features.First(f => f.Feature.Name == "Finance.Enabled").Value.Should().Be("false");
        eCore
            .Features.First(f => f.Feature.Name == "CatalogPricing.Enabled")
            .Value.Should()
            .Be("false");

        var eCommerce = editions.Single(e => e.Name == "enterprise-commerce");
        eCommerce.EditionCategory?.Name.Should().Be("general");
        eCommerce.FallbackEditionId.Should().Be(eCore.Id);
        eCommerce.IsContactSalesOnly.Should().BeTrue();
        eCommerce.IsSelfServiceEnabled.Should().BeFalse();
        eCommerce.AllowMonthly.Should().BeFalse();
        eCommerce.AllowYearly.Should().BeFalse();
        eCommerce.AllowLifetime.Should().BeFalse();
        eCommerce.AllowTrial.Should().BeFalse();
        eCommerce.RecommendationLabels.Should().BeNull();
        eCommerce.Prices.Should().BeEmpty();
        eCommerce
            .Features.First(f => f.Feature.Name == "Finance.Enabled")
            .Value.Should()
            .Be("true");
        eCommerce
            .Features.First(f => f.Feature.Name == "CatalogPricing.Enabled")
            .Value.Should()
            .Be("true");
        eCommerce.Features.First(f => f.Feature.Name == "Venue.Enabled").Value.Should().Be("false");
        eCommerce
            .Features.First(f => f.Feature.Name == "SportsCore.Enabled")
            .Value.Should()
            .Be("false");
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
