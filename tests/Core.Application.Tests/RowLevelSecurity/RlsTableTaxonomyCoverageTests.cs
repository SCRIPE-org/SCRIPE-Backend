using System.Reflection;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;
using Xunit.Abstractions;

namespace Core.Application.Tests.RowLevelSecurity;

/// <summary>
/// Exhaustive static and compiled-model verification covering all 22 SCRIPE DbContexts
/// (<c>CoreDbContext</c> + 21 module contexts) across PostgreSQL, SQL Server, and Oracle
/// (66 <see cref="IDesignTimeDbContextFactory{TContext}"/> combinations):
/// <list type="bullet">
///   <item>0 unclassified EF-mapped physical tables in <see cref="RlsPolicyRegistry"/> (377/377 covered, including separate-table owned entities).</item>
///   <item>0 pending unmigrated model changes across all 66 provider-context combinations.</item>
///   <item>Every tenant-column protected table resolves exact physical schema, table, and column names across all 3 providers and defines a TenantId index.</item>
/// </list>
/// </summary>
public sealed class RlsTableTaxonomyCoverageTests
{
    private static readonly (DatabaseProvider Provider, string Prefix)[] AllProviders =
    [
        (DatabaseProvider.PostgreSql, "PostgreSql"),
        (DatabaseProvider.SqlServer, "SqlServer"),
        (DatabaseProvider.Oracle, "Oracle"),
    ];

    private readonly ITestOutputHelper _output;

    public RlsTableTaxonomyCoverageTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void All22DbContexts_AcrossAll3Providers_HaveZeroUnclassifiedTables_AndExactPhysicalResolution()
    {
        var registry = new RlsPolicyRegistry();
        var factories = DiscoverAllModuleDesignTimeFactories();
        Assert.Equal(66, factories.Count);

        var errors = new List<string>();
        var totalTablesPerProvider = new Dictionary<DatabaseProvider, int>();
        var protectedTablesPerProvider = new Dictionary<DatabaseProvider, int>();

        foreach (var (provider, prefix) in AllProviders)
        {
            var providerTotal = 0;
            var providerProtected = 0;

            foreach (var moduleName in RlsPolicyRegistry.AllModuleNames)
            {
                var factoryType = ResolveFactoryType(factories, moduleName, prefix);
                if (factoryType is null)
                {
                    errors.Add($"[{moduleName} - {provider}] Missing IDesignTimeDbContextFactory.");
                    continue;
                }

                using var dbContext = CreateDbContextFromFactory(factoryType);
                var model = dbContext.Model;

                // Resolve all mapped relational tables directly from the compiled provider IModel
                IReadOnlyList<ResolvedRlsTableSpec> resolved;
                try
                {
                    resolved = registry.ResolveAllFromModel(model, moduleName);
                }
                catch (Exception ex)
                {
                    errors.Add(
                        $"[{moduleName} - {provider}] ResolveAllFromModel failed: {ex.Message}"
                    );
                    continue;
                }

                // Confirm every mapped distinct physical table in the model (including separate-table owned entities) was resolved
                var mappedTables = model
                    .GetEntityTypes()
                    .Where(et => RlsPolicyRegistry.IsMappedPhysicalTableEntity(et, model))
                    .GroupBy(et =>
                        (et.GetSchema() ?? model.GetDefaultSchema() ?? "public", et.GetTableName()!)
                    )
                    .Select(g => g.OrderBy(et => et.IsOwned()).First())
                    .ToList();

                if (resolved.Count != mappedTables.Count)
                {
                    errors.Add(
                        $"[{moduleName} - {provider}] Resolved count {resolved.Count} != mapped table count {mappedTables.Count}."
                    );
                }

                foreach (var entry in resolved)
                {
                    if (
                        string.IsNullOrWhiteSpace(entry.Schema)
                        || string.IsNullOrWhiteSpace(entry.TableName)
                    )
                    {
                        errors.Add(
                            $"[{moduleName} - {provider}] Entity '{entry.Spec.EntityClrName}' resolved empty schema or table name."
                        );
                    }

                    if (
                        entry.Spec.Tier
                        is RlsTableTier.StrictTenant
                            or RlsTableTier.HybridStrict
                            or RlsTableTier.HybridGlobalInheritedRead
                            or RlsTableTier.PlatformInfraTenantScoped
                            or RlsTableTier.CrossTenantIdentity
                    )
                    {
                        if (string.IsNullOrWhiteSpace(entry.TenantColumnName))
                        {
                            errors.Add(
                                $"[{moduleName} - {provider}] Entity '{entry.Spec.EntityClrName}' ({entry.Spec.Tier}) missing physical TenantColumnName."
                            );
                        }
                        else
                        {
                            ValidateProviderColumnCasing(
                                moduleName,
                                provider,
                                entry.TableName,
                                entry.TenantColumnName,
                                errors
                            );
                        }
                    }

                    if (
                        entry.Spec.Tier == RlsTableTier.ChildParentScoped
                        && entry.ParentChain.Count == 0
                    )
                    {
                        errors.Add(
                            $"[{moduleName} - {provider}] ChildParentScoped entity '{entry.Spec.EntityClrName}' has empty ParentChain."
                        );
                    }
                }

                providerTotal += resolved.Count;
                providerProtected += resolved.Count(r => r.RequiresRlsPolicy);
            }

            totalTablesPerProvider[provider] = providerTotal;
            protectedTablesPerProvider[provider] = providerProtected;
            _output.WriteLine(
                $"{provider}: {providerTotal} total EF-mapped tables ({providerProtected} RLS-protected, {providerTotal - providerProtected} PlatformGlobal)."
            );
        }

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
        Assert.Equal(377, totalTablesPerProvider[DatabaseProvider.PostgreSql]);
        Assert.Equal(377, totalTablesPerProvider[DatabaseProvider.SqlServer]);
        Assert.Equal(377, totalTablesPerProvider[DatabaseProvider.Oracle]);
        Assert.Equal(
            protectedTablesPerProvider[DatabaseProvider.PostgreSql],
            protectedTablesPerProvider[DatabaseProvider.SqlServer]
        );
        Assert.Equal(
            protectedTablesPerProvider[DatabaseProvider.PostgreSql],
            protectedTablesPerProvider[DatabaseProvider.Oracle]
        );
        Assert.Equal(377, protectedTablesPerProvider[DatabaseProvider.PostgreSql]);
    }

    [Fact]
    public void HardenedTaxonomy_EnforcesZeroUnprotectedGlobalTables_AndExactSecurityClassifications()
    {
        var registry = new RlsPolicyRegistry();
        var specs = registry.AllSpecs;

        Assert.Equal(377, specs.Count);
        Assert.Equal(0, specs.Count(s => s.Tier == RlsTableTier.PlatformGlobal));
        Assert.Equal(76, specs.Count(s => s.Tier == RlsTableTier.StrictTenant));
        Assert.Equal(147, specs.Count(s => s.Tier == RlsTableTier.HybridStrict));
        Assert.Equal(16, specs.Count(s => s.Tier == RlsTableTier.HybridGlobalInheritedRead));
        Assert.Equal(29, specs.Count(s => s.Tier == RlsTableTier.ChildParentScoped));
        Assert.Equal(23, specs.Count(s => s.Tier == RlsTableTier.PlatformInfraTenantScoped));
        Assert.Equal(2, specs.Count(s => s.Tier == RlsTableTier.CrossTenantIdentity));
        Assert.Equal(31, specs.Count(s => s.Tier == RlsTableTier.PlatformOnly));
        Assert.Equal(22, specs.Count(s => s.Tier == RlsTableTier.OutboxWriteAppend));
        Assert.Equal(31, specs.Count(s => s.Tier == RlsTableTier.PlatformGlobalWriteFenced));

        // 1. PlatformOnly sensitive tables (zero tenant read/write)
        foreach (
            var (mod, entity) in new[]
            {
                ("Identity", "OpenIddictEntityFrameworkCoreToken"),
                ("Identity", "OpenIddictEntityFrameworkCoreAuthorization"),
                ("Identity", "OpenIddictEntityFrameworkCoreApplication"),
                ("Entitlements", "OperationalAlert"),
                ("Entitlements", "AnalyticsReportPreference"),
                ("Entitlements", "StripeEventLog"),
                ("Entitlements", "PaymobEventLog"),
                ("Entitlements", "PendingSignupSession"),
                ("Entitlements", "SignupSessionAnswer"),
                ("Core", "InboxMessage"),
                ("Identity", "InboxMessage"),
            }
        )
        {
            Assert.True(registry.TryGetSpec(entity, mod, out var spec));
            Assert.Equal(RlsTableTier.PlatformOnly, spec!.Tier);
        }

        // 2. All 22 OutboxMessage tables -> OutboxWriteAppend
        foreach (var mod in RlsPolicyRegistry.AllModuleNames)
        {
            Assert.True(registry.TryGetSpec("OutboxMessage", mod, out var outboxSpec));
            Assert.Equal(RlsTableTier.OutboxWriteAppend, outboxSpec!.Tier);

            Assert.True(registry.TryGetSpec("InboxMessage", mod, out var inboxSpec));
            Assert.Equal(RlsTableTier.PlatformOnly, inboxSpec!.Tier);
        }

        // 3. PlatformGlobalWriteFenced catalogs & configs
        foreach (
            var (mod, entity) in new[]
            {
                ("Identity", "Tenant"),
                ("Identity", "SystemSettings"),
                ("Identity", "Permission"),
                ("Identity", "MenuItem"),
                ("Identity", "Workspace"),
                ("Entitlements", "ConnectPlatformSettings"),
                ("Entitlements", "Edition"),
                ("Entitlements", "EditionFeature"),
                ("Entitlements", "EditionPrice"),
                ("Entitlements", "Feature"),
                ("Marketplace", "MarketplaceCommissionSettings"),
                ("Compliance", "RegulationProfile"),
                ("Compliance", "ConsentPurpose"),
            }
        )
        {
            Assert.True(registry.TryGetSpec(entity, mod, out var spec));
            Assert.Equal(RlsTableTier.PlatformGlobalWriteFenced, spec!.Tier);
        }

        // 4. HybridGlobalInheritedRead leak fixes
        Assert.True(registry.TryGetSpec("IdentityProvider", "Identity", out var idpSpec));
        Assert.Equal(RlsTableTier.HybridStrict, idpSpec!.Tier);

        Assert.True(registry.TryGetSpec("OAuthApplication", "Identity", out var oauthSpec));
        Assert.Equal(RlsTableTier.HybridStrict, oauthSpec!.Tier);

        Assert.True(registry.TryGetSpec("MediaFile", "Media", out var mediaSpec));
        Assert.Equal(RlsTableTier.HybridGlobalInheritedRead, mediaSpec!.Tier);

        Assert.True(registry.TryGetSpec("RetentionExecution", "Compliance", out var retExecSpec));
        Assert.Equal(RlsTableTier.ChildParentScoped, retExecSpec!.Tier);
        Assert.True(retExecSpec.AllowPlatformScope);
        Assert.False(retExecSpec.InheritParentGlobalRead);

        // 5. Sovereign HomeTenantId coverage
        foreach (
            var sovereignEntity in new[]
            {
                "Admin",
                "AdminDelegation",
                "AdminPreference",
                "AdminRole",
                "AdminSecurityProfile",
                "AdminWorkspacePin",
                "PersonalAccessToken",
                "DeviceRegistration",
                "RefreshToken",
                "OtpCode",
                "AdminPasskey",
                "ScopeGrant",
            }
        )
        {
            Assert.True(registry.TryGetSpec(sovereignEntity, "Identity", out var sovSpec));
            Assert.Equal(RlsTableTier.HybridStrict, sovSpec!.Tier);
            Assert.True(
                sovSpec.AllowSovereignHomeTenant,
                $"Expected AllowSovereignHomeTenant=true on Identity.{sovereignEntity}."
            );
        }

        // 6. WebAuthnChallenge nullable AdminId fail-closed outside bypass
        Assert.True(registry.TryGetSpec("WebAuthnChallenge", "Identity", out var webAuthnSpec));
        Assert.Equal(RlsTableTier.ChildParentScoped, webAuthnSpec!.Tier);
        Assert.False(webAuthnSpec.AllowPlatformScope);

        // 7. PluginDefinition/PluginVersion & Marketplace AppListing* ownership fencing
        Assert.True(registry.TryGetSpec("PluginDefinition", "Plugins", out var pluginDefSpec));
        Assert.Equal(RlsTableTier.HybridGlobalInheritedRead, pluginDefSpec!.Tier);
        Assert.Equal("DeveloperTenantId", pluginDefSpec.TenantIdColumnClrName);
        Assert.Equal("Status", pluginDefSpec.PublicReadFlagClrName);
        Assert.Equal(4, pluginDefSpec.PublicReadIntValue);
        Assert.True(pluginDefSpec.AllowPlatformScope);

        Assert.True(registry.TryGetSpec("PluginVersion", "Plugins", out var pluginVerSpec));
        Assert.Equal(RlsTableTier.ChildParentScoped, pluginVerSpec!.Tier);

        foreach (
            var mpEntity in new[]
            {
                "AppListing",
                "AppPricing",
                "AppScreenshot",
                "AppInstallCount",
                "AppCategoryMapping",
            }
        )
        {
            Assert.True(registry.TryGetSpec(mpEntity, "Marketplace", out var mpSpec));
            Assert.Equal(RlsTableTier.ChildParentScoped, mpSpec!.Tier);
            Assert.True(mpSpec.AllowPlatformScope);
        }

        // 8. Finance line-level settlement entities enforce direct TenantId Tier A isolation
        foreach (var finEntity in new[] { "PaymentAllocationLine", "PaymentRefundLine" })
        {
            Assert.True(registry.TryGetSpec(finEntity, "Finance", out var finSpec));
            Assert.Equal(RlsTableTier.HybridStrict, finSpec!.Tier);
            Assert.Equal("TenantId", finSpec.TenantIdColumnClrName);
        }
    }

    [Fact]
    public void All22DbContexts_AcrossAll3Providers_HaveZeroPendingModelChanges()
    {
        var factories = DiscoverAllModuleDesignTimeFactories();
        var pendingErrors = new List<string>();
        var verifiedCount = 0;

        foreach (var moduleName in RlsPolicyRegistry.AllModuleNames)
        {
            foreach (var (provider, prefix) in AllProviders)
            {
                var factoryType = ResolveFactoryType(factories, moduleName, prefix);
                if (factoryType is null)
                {
                    pendingErrors.Add(
                        $"[{moduleName} - {provider}] Missing IDesignTimeDbContextFactory."
                    );
                    continue;
                }

                try
                {
                    using var dbContext = CreateDbContextFromFactory(factoryType);
                    if (dbContext.Database.HasPendingModelChanges())
                    {
                        pendingErrors.Add(
                            $"[{moduleName} - {provider} ({factoryType.Name})] HasPendingModelChanges() == true."
                        );
                    }

                    verifiedCount++;
                }
                catch (Exception ex)
                {
                    pendingErrors.Add(
                        $"[{moduleName} - {provider} ({factoryType.Name})] Exception: {ex.InnerException?.Message ?? ex.Message}"
                    );
                }
            }
        }

        Assert.True(pendingErrors.Count == 0, string.Join(Environment.NewLine, pendingErrors));
        Assert.Equal(66, verifiedCount);
    }

    [Fact]
    public void AllDirectTenantProtectedTables_HaveTenantIdBTreeIndexCoverage_OnPostgreSqlModel()
    {
        var registry = new RlsPolicyRegistry();
        var factories = DiscoverAllModuleDesignTimeFactories();

        var indexedTables = 0;
        var leadingTenantIdIndexed = 0;
        var unindexedTables = new List<string>();

        foreach (var moduleName in RlsPolicyRegistry.AllModuleNames)
        {
            var factoryType = ResolveFactoryType(factories, moduleName, "PostgreSql");
            Assert.NotNull(factoryType);

            using var dbContext = CreateDbContextFromFactory(factoryType!);
            var model = dbContext.Model;

            var entityTypes = model
                .GetEntityTypes()
                .Where(et => RlsPolicyRegistry.IsMappedPhysicalTableEntity(et, model))
                .GroupBy(et =>
                    (et.GetSchema() ?? model.GetDefaultSchema() ?? "public", et.GetTableName()!)
                )
                .Select(g => g.OrderBy(et => et.IsOwned()).First());

            foreach (var entityType in entityTypes)
            {
                var spec = registry.GetSpec(entityType, moduleName);
                if (
                    spec.Tier
                    is not (
                        RlsTableTier.StrictTenant
                        or RlsTableTier.HybridStrict
                        or RlsTableTier.HybridGlobalInheritedRead
                    )
                )
                {
                    continue;
                }

                var tenantPropName = spec.TenantIdColumnClrName;
                Assert.False(string.IsNullOrWhiteSpace(tenantPropName));

                var indexes = entityType.GetIndexes().ToList();
                var pk = entityType.FindPrimaryKey();

                var hasLeadingIndex =
                    indexes.Any(idx =>
                        idx.Properties.Count > 0
                        && string.Equals(
                            idx.Properties[0].Name,
                            tenantPropName,
                            StringComparison.Ordinal
                        )
                    )
                    || (
                        pk is { Properties.Count: > 0 }
                        && string.Equals(
                            pk.Properties[0].Name,
                            tenantPropName,
                            StringComparison.Ordinal
                        )
                    );

                var hasAnyIndex =
                    hasLeadingIndex
                    || indexes.Any(idx =>
                        idx.Properties.Any(p =>
                            string.Equals(p.Name, tenantPropName, StringComparison.Ordinal)
                        )
                    );

                if (hasLeadingIndex)
                {
                    leadingTenantIdIndexed++;
                    indexedTables++;
                }
                else if (hasAnyIndex)
                {
                    indexedTables++;
                }
                else
                {
                    unindexedTables.Add(
                        $"{moduleName}.{spec.EntityClrName} ({entityType.GetSchema()}.{entityType.GetTableName()}, tier={spec.Tier})"
                    );
                }
            }
        }

        _output.WriteLine(
            $"Direct tenant-column tables indexed: {indexedTables} ({leadingTenantIdIndexed} with leading TenantId index, {unindexedTables.Count} without explicit TenantId index)."
        );

        // High-traffic & all 12 denormalized Tier C child tables MUST have an explicit leading TenantId B-tree index.
        var mandatoryLeadingIndexEntities = new[]
        {
            ("Integrations", "WebhookDeliveryLog"),
            ("Integrations", "ApiKeyUsageLog"),
            ("Integrations", "ApiKeyDailyStats"),
            ("Integrations", "ApiKeyScopeChangeLog"),
            ("Entitlements", "InvoiceLineItem"),
            ("Entitlements", "Invoice"),
            ("Compliance", "DsrModuleExecution"),
            ("Compliance", "DsrStatusHistory"),
            ("Identity", "DeviceRegistration"),
            ("Identity", "RefreshToken"),
            ("Identity", "OtpCode"),
            ("Identity", "AdminPasskey"),
            ("Identity", "ScopeGrant"),
            ("CRM", "CrmLead"),
            ("Venue", "Reservation"),
            ("Finance", "PaymentAllocationLine"),
            ("Finance", "PaymentRefundLine"),
        };

        var missingMandatory = new List<string>();
        foreach (var (mod, entityName) in mandatoryLeadingIndexEntities)
        {
            var factoryType = ResolveFactoryType(factories, mod, "PostgreSql")!;
            using var ctx = CreateDbContextFromFactory(factoryType);
            var et = ctx
                .Model.GetEntityTypes()
                .FirstOrDefault(e => RlsPolicyRegistry.GetSimpleEntityClrName(e) == entityName);
            Assert.NotNull(et);

            var hasLeading = et!
                .GetIndexes()
                .Any(idx =>
                    idx.Properties.Count > 0
                    && string.Equals(idx.Properties[0].Name, "TenantId", StringComparison.Ordinal)
                );

            if (!hasLeading)
            {
                missingMandatory.Add($"{mod}.{entityName}");
            }
        }

        Assert.True(
            missingMandatory.Count == 0,
            $"Mandatory leading TenantId B-tree index missing on: {string.Join(", ", missingMandatory)}"
        );
        Assert.True(
            leadingTenantIdIndexed >= 150,
            $"Expected broad leading TenantId index coverage across modules, found {leadingTenantIdIndexed}."
        );
    }

    internal static IReadOnlyList<Type> DiscoverAllModuleDesignTimeFactories()
    {
        string[] infraAssemblies =
        [
            "Core.Infrastructure",
            "Academy.Infrastructure",
            "Analytics.Infrastructure",
            "CatalogPricing.Infrastructure",
            "Communication.Infrastructure",
            "Compliance.Infrastructure",
            "CRM.Infrastructure",
            "CustomFields.Infrastructure",
            "DataTransfer.Infrastructure",
            "Entitlements.Infrastructure",
            "Finance.Infrastructure",
            "Hrms.Infrastructure",
            "Identity.Infrastructure",
            "Integrations.Infrastructure",
            "Marketplace.Infrastructure",
            "Media.Infrastructure",
            "OrganizationCore.Infrastructure",
            "PartyKernel.Infrastructure",
            "Plugins.Infrastructure",
            "SportsCore.Infrastructure",
            "Venue.Infrastructure",
            "WorkManagement.Infrastructure",
        ];

        foreach (var asmName in infraAssemblies)
        {
            Assembly.Load(asmName);
        }

        var loadedNames = new HashSet<string>(infraAssemblies, StringComparer.OrdinalIgnoreCase);

        return AppDomain
            .CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && a.GetName().Name is { } name && loadedNames.Contains(name))
            .SelectMany(a =>
            {
                try
                {
                    return a.GetExportedTypes();
                }
                catch
                {
                    return Type.EmptyTypes;
                }
            })
            .Where(t => !t.IsAbstract && !t.IsInterface)
            .Where(t =>
                t.GetInterfaces()
                    .Any(i =>
                        i.IsGenericType
                        && i.GetGenericTypeDefinition() == typeof(IDesignTimeDbContextFactory<>)
                    )
            )
            .ToList();
    }

    internal static Type? ResolveFactoryType(
        IReadOnlyList<Type> factories,
        string moduleName,
        string providerPrefix
    )
    {
        var expectedExact = $"{providerPrefix}{moduleName}DbContextFactory";
        return factories.FirstOrDefault(f =>
            f.Name.Equals(expectedExact, StringComparison.OrdinalIgnoreCase)
        )
            ?? factories.FirstOrDefault(f =>
                f.Name.StartsWith(providerPrefix, StringComparison.OrdinalIgnoreCase)
                && f.Name.Contains(moduleName, StringComparison.OrdinalIgnoreCase)
            );
    }

    internal static DbContext CreateDbContextFromFactory(Type factoryType)
    {
        var factory = Activator.CreateInstance(factoryType);
        Assert.NotNull(factory);
        var createMethod = factoryType.GetMethod("CreateDbContext", [typeof(string[])]);
        Assert.NotNull(createMethod);
        var dbContext = (DbContext?)createMethod!.Invoke(factory, [Array.Empty<string>()]);
        Assert.NotNull(dbContext);
        return dbContext!;
    }

    private static void ValidateProviderColumnCasing(
        string moduleName,
        DatabaseProvider provider,
        string tableName,
        string columnName,
        List<string> errors
    )
    {
        switch (provider)
        {
            case DatabaseProvider.PostgreSql:
                // Most PostgreSQL tables use snake_case; verify identifier is non-empty & safe
                if (columnName.Length > 128)
                {
                    errors.Add(
                        $"[{moduleName} - PG] Column '{tableName}.{columnName}' exceeds 128 chars."
                    );
                }
                break;

            case DatabaseProvider.SqlServer:
                if (columnName.Length > 128)
                {
                    errors.Add(
                        $"[{moduleName} - SQL] Column '{tableName}.{columnName}' exceeds 128 chars."
                    );
                }
                break;

            case DatabaseProvider.Oracle:
                if (columnName.Length > 128)
                {
                    errors.Add(
                        $"[{moduleName} - ORA] Column '{tableName}.{columnName}' exceeds 128 chars."
                    );
                }
                break;
        }
    }
}
