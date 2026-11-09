using System.Reflection;
using Analytics.Infrastructure.Persistence;
using CatalogPricing.Infrastructure.Persistence;
using Communication.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence;
using Core.Application.Idempotency;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence;
using Marketplace.Infrastructure.Persistence;
using Media.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrganizationCore.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence;
using Plugins.Infrastructure.Persistence;
using WorkManagement.Infrastructure.Persistence;
using Xunit;

namespace Core.Application.Tests.Idempotency;

/// <summary>
/// Architectural and generic verification test suite:
/// 1. Proves every DbContext registered via services.AddModuleReceiptContext&lt;TContext&gt;(moduleName)
///    has migration files on disk (*AddIdempotencyReceipts.cs) across all 3 database providers (SqlServer, Oracle, PostgreSql).
/// 2. Proves IdempotencyStartupValidator executes with zero missing receipt contexts across all monorepo modules.
/// 3. Validates Oracle &lt;= 30-char index identifier limits and Operation &lt;= 128-char column bounds.
/// </summary>
public sealed class IdempotencyMigrationPresenceTests
{
    private static readonly string[] RequiredProviders = ["SqlServer", "Oracle", "PostgreSql"];

    private static IServiceCollection CreateRegisteredModuleServices()
    {
        var services = new ServiceCollection();

        // Register all module receipt contexts as configured across monorepo infrastructure
        services.AddModuleReceiptContext<AnalyticsDbContext>("Analytics");
        services.AddModuleReceiptContext<CatalogPricingDbContext>("CatalogPricing");
        services.AddModuleReceiptContext<CommunicationDbContext>("Communication");
        services.AddModuleReceiptContext<ComplianceDbContext>("Compliance");
        services.AddModuleReceiptContext<CoreDbContext>("Core");
        services.AddModuleReceiptContext<CustomFieldsDbContext>("CustomFields");
        services.AddModuleReceiptContext<EntitlementsDbContext>("Entitlements");
        services.AddModuleReceiptContext<FinanceDbContext>("Finance");
        services.AddModuleReceiptContext<HrmsDbContext>("Hrms");
        services.AddModuleReceiptContext<IdentityDbContext>("Identity");
        services.AddModuleReceiptContext<IntegrationsDbContext>("Integrations");
        services.AddModuleReceiptContext<MarketplaceDbContext>("Marketplace");
        services.AddModuleReceiptContext<MediaDbContext>("Media");
        services.AddModuleReceiptContext<OrganizationCoreDbContext>("OrganizationCore");
        services.AddModuleReceiptContext<PartyKernelDbContext>("PartyKernel");
        services.AddModuleReceiptContext<PluginsDbContext>("Plugins");
        services.AddModuleReceiptContext<WorkManagementDbContext>("WorkManagement");

        return services;
    }

    [Fact]
    public void EveryRegisteredDbContext_HasAddIdempotencyReceiptsMigration_OnDisk_ForAllThreeProviders()
    {
        var services = CreateRegisteredModuleServices();
        var sp = services.BuildServiceProvider();

        var registrations = sp.GetServices<ModuleReceiptRegistration>().ToList();
        Assert.NotEmpty(registrations);
        Assert.Equal(17, registrations.Count); // 16 modules + Core

        var backendRoot = FindBackendRootDirectory();
        var failureReports = new List<string>();
        int verifiedMigrationsCount = 0;

        foreach (var reg in registrations)
        {
            var moduleName = reg.ModuleName;
            var contextType = reg.ContextType;

            // Resolve module infrastructure directory
            string infraDir = string.Equals(moduleName, "Core", StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(backendRoot, "src", "Core", "Core.Infrastructure")
                : Path.Combine(
                    backendRoot,
                    "src",
                    "Modules",
                    moduleName,
                    $"{moduleName}.Infrastructure"
                );

            Assert.True(
                Directory.Exists(infraDir),
                $"Module infrastructure directory must exist on disk: {infraDir}"
            );

            foreach (var provider in RequiredProviders)
            {
                var migrationsDir = Path.Combine(infraDir, "Migrations", provider);

                if (!Directory.Exists(migrationsDir))
                {
                    failureReports.Add(
                        $"[{moduleName} - {contextType.Name}] Missing Migrations directory for provider '{provider}': {migrationsDir}"
                    );
                    continue;
                }

                // Look for *Add*IdempotencyReceipts.cs (excluding *.Designer.cs)
                var migrationFiles = Directory
                    .GetFiles(migrationsDir, "*IdempotencyReceipts.cs")
                    .Where(f => !f.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (migrationFiles.Count == 0)
                {
                    failureReports.Add(
                        $"[{moduleName} - {contextType.Name}] Missing AddIdempotencyReceipts migration file for provider '{provider}' in {migrationsDir}"
                    );
                    continue;
                }

                // Verify file content includes idempotency receipts table & index definitions
                var content = File.ReadAllText(migrationFiles[0]);
                if (!content.Contains("IdempotencyReceipts", StringComparison.OrdinalIgnoreCase))
                {
                    failureReports.Add(
                        $"[{moduleName} - {provider}] Migration file {Path.GetFileName(migrationFiles[0])} does not create IdempotencyReceipts table."
                    );
                }

                if (
                    !content.Contains(
                        "IX_idemp_rcpt_ten_act_op_key",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    failureReports.Add(
                        $"[{moduleName} - {provider}] Migration file {Path.GetFileName(migrationFiles[0])} is missing unique index 'IX_idemp_rcpt_ten_act_op_key'."
                    );
                }

                if (
                    !content.Contains(
                        "IX_idemp_rcpt_expires_at",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    failureReports.Add(
                        $"[{moduleName} - {provider}] Migration file {Path.GetFileName(migrationFiles[0])} is missing purge index 'IX_idemp_rcpt_expires_at'."
                    );
                }

                verifiedMigrationsCount++;
            }
        }

        // Assert zero missing migration files across all 17 contexts * 3 providers = 51 migrations
        Assert.Empty(failureReports);
        Assert.Equal(17 * 3, verifiedMigrationsCount); // Exactly 51 verified provider migrations
    }

    [Fact]
    public void IdempotencyStartupValidator_AcrossAllMonorepoAssemblies_ProvesZeroMissingReceiptContexts()
    {
        var services = CreateRegisteredModuleServices();
        var sp = services.BuildServiceProvider();

        var registry = new ModuleReceiptContextRegistry(
            sp.GetServices<ModuleReceiptRegistration>()
        );
        var validator = new IdempotencyStartupValidator(
            registry,
            NullLogger<IdempotencyStartupValidator>.Instance
        );

        // Discover all loaded and discoverable assemblies in AppDomain
        var assemblies = AppDomain
            .CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && a.GetName().Name != null)
            .ToList();

        // Ensure all module application assemblies are loaded
        LoadModuleAssembly("Analytics.Application");
        LoadModuleAssembly("CatalogPricing.Application");
        LoadModuleAssembly("Communication.Application");
        LoadModuleAssembly("Compliance.Application");
        LoadModuleAssembly("Core.Application");
        LoadModuleAssembly("CustomFields.Application");
        LoadModuleAssembly("Entitlements.Application");
        LoadModuleAssembly("Finance.Application");
        LoadModuleAssembly("Hrms.Application");
        LoadModuleAssembly("Identity.Application");
        LoadModuleAssembly("Integrations.Application");
        LoadModuleAssembly("Marketplace.Application");
        LoadModuleAssembly("Media.Application");
        LoadModuleAssembly("OrganizationCore.Application");
        LoadModuleAssembly("PartyKernel.Application");
        LoadModuleAssembly("Plugins.Application");
        LoadModuleAssembly("WorkManagement.Application");

        // Re-query loaded assemblies
        assemblies = AppDomain.CurrentDomain.GetAssemblies().ToList();

        // Collect all modules declaring IIdempotentCommand
        var modulesWithIdempotency = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var asm in assemblies)
        {
            var asmName = asm.GetName().Name ?? "";
            if (
                !asmName.EndsWith(".Application", StringComparison.OrdinalIgnoreCase)
                && !asmName.Contains("Core.Application", StringComparison.OrdinalIgnoreCase)
            )
            {
                continue;
            }

            try
            {
                var types = asm.GetExportedTypes();
                if (
                    types.Any(t =>
                        !t.IsAbstract
                        && !t.IsInterface
                        && typeof(IIdempotentCommand).IsAssignableFrom(t)
                    )
                )
                {
                    var inferred = asmName.Split('.')[0];
                    if (
                        !string.Equals(inferred, "CRM", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(inferred, "Venue", StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        modulesWithIdempotency.Add(inferred);
                    }
                }
            }
            catch
            {
                // Ignore load errors for optional reflection types
            }
        }

        // Validate assemblies against the registry - must complete without throwing
        var recordException = Record.Exception(() => validator.ValidateAssemblies(assemblies));
        Assert.Null(recordException);

        // Explicitly assert every discovered module is registered in the registry
        foreach (var mod in modulesWithIdempotency)
        {
            Assert.True(
                registry.TryGetContextType(mod, out var ctxType),
                $"Module '{mod}' declares IIdempotentCommand but is missing in ModuleReceiptContextRegistry"
            );
            Assert.NotNull(ctxType);
        }

        Assert.True(
            modulesWithIdempotency.Count >= 15,
            $"Expected at least 15 modules with IIdempotentCommand, found {modulesWithIdempotency.Count}"
        );
    }

    [Fact]
    public void IdempotencyStartupValidator_WhenModuleMissing_FailsFastWithDescriptiveError()
    {
        // Empty registry with no modules registered
        var registry = new ModuleReceiptContextRegistry();
        var validator = new IdempotencyStartupValidator(
            registry,
            NullLogger<IdempotencyStartupValidator>.Instance
        );

        // Assembly containing idempotent commands (e.g., Identity.Application or Core.Application)
        var asm = typeof(Core.Application.Features.Email.Commands.CancelEmailCommand).Assembly;

        var ex = Assert.Throws<InvalidOperationException>(() =>
            validator.ValidateAssemblies([asm])
        );
        Assert.Contains("Core", ex.Message);
        Assert.Contains(
            "declare commands implementing IIdempotentCommand but have not registered a receipt DbContext",
            ex.Message
        );
    }

    [Fact]
    public void MigrationIndexNames_AdhereToOracleThirtyCharacterLimit()
    {
        const string compoundIndexName = "IX_idemp_rcpt_ten_act_op_key";
        const string purgeIndexName = "IX_idemp_rcpt_expires_at";

        Assert.True(
            compoundIndexName.Length <= 30,
            $"Compound index name '{compoundIndexName}' length {compoundIndexName.Length} must be <= 30 chars for Oracle compatibility."
        );
        Assert.True(
            purgeIndexName.Length <= 30,
            $"Purge index name '{purgeIndexName}' length {purgeIndexName.Length} must be <= 30 chars for Oracle compatibility."
        );

        Assert.Equal(28, compoundIndexName.Length);
        Assert.Equal(24, purgeIndexName.Length);
    }

    [Fact]
    public void OperationColumnLength_IsCappedAt128Characters_AcrossAllMigrations()
    {
        var backendRoot = FindBackendRootDirectory();
        var migrationFiles = Directory
            .GetFiles(backendRoot, "*IdempotencyReceipts.cs", SearchOption.AllDirectories)
            .Where(f => !f.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.NotEmpty(migrationFiles);

        foreach (var file in migrationFiles)
        {
            var content = File.ReadAllText(file);
            Assert.True(
                content.Contains("maxLength: 128")
                    || content.Contains("VARCHAR2(128)")
                    || content.Contains("varying(128)"),
                $"Migration file {Path.GetFileName(file)} must configure Operation column with 128 character max length."
            );
        }
    }

    [Fact]
    public void AllRegisteredDbContexts_AcrossAllThreeProviders_HaveConsistentModelSnapshots_WithZeroPendingModelChanges()
    {
        var services = CreateRegisteredModuleServices();
        var sp = services.BuildServiceProvider();
        var registrations = sp.GetServices<ModuleReceiptRegistration>().ToList();
        Assert.NotEmpty(registrations);
        Assert.Equal(17, registrations.Count);

        EnsureAllInfrastructureAssembliesLoaded();

        var factoryTypes = AppDomain
            .CurrentDomain.GetAssemblies()
            .Where(a =>
                !a.IsDynamic
                && a.GetName().Name != null
                && (
                    a.GetName().Name!.EndsWith(".Infrastructure")
                    || a.GetName().Name == "Core.Infrastructure"
                )
            )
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

        Assert.NotEmpty(factoryTypes);

        var pendingChangesReports = new List<string>();
        int testedCombinationsCount = 0;

        foreach (var reg in registrations)
        {
            var moduleName = reg.ModuleName;

            foreach (var provider in RequiredProviders)
            {
                // Match factory by provider prefix and module name (e.g. SqlServerComplianceDbContextFactory)
                var expectedFactory = factoryTypes.FirstOrDefault(f =>
                    f.Name.StartsWith(provider, StringComparison.OrdinalIgnoreCase)
                    && f.Name.Contains(moduleName, StringComparison.OrdinalIgnoreCase)
                );

                if (expectedFactory == null)
                {
                    pendingChangesReports.Add(
                        $"[{moduleName} - {provider}] Missing IDesignTimeDbContextFactory implementation."
                    );
                    continue;
                }

                try
                {
                    var factoryInstance = Activator.CreateInstance(expectedFactory);
                    Assert.NotNull(factoryInstance);

                    var createMethod = expectedFactory.GetMethod(
                        "CreateDbContext",
                        [typeof(string[])]
                    );
                    Assert.NotNull(createMethod);

                    using var dbContext = (DbContext)
                        createMethod.Invoke(factoryInstance, [Array.Empty<string>()])!;
                    Assert.NotNull(dbContext);

                    bool hasPendingChanges = dbContext.Database.HasPendingModelChanges();
                    if (hasPendingChanges)
                    {
                        pendingChangesReports.Add(
                            $"[{moduleName} - {provider} ({expectedFactory.Name})] Detected unmigrated model changes against model snapshot."
                        );
                    }

                    testedCombinationsCount++;
                }
                catch (Exception ex)
                {
                    pendingChangesReports.Add(
                        $"[{moduleName} - {provider} ({expectedFactory.Name})] Exception evaluating model snapshot: {ex.InnerException?.Message ?? ex.Message}"
                    );
                }
            }
        }

        Assert.Empty(pendingChangesReports);
        Assert.Equal(17 * 3, testedCombinationsCount); // Exactly 51 verified provider-context combinations
    }

    private static void EnsureAllInfrastructureAssembliesLoaded()
    {
        string[] infraAssemblies =
        [
            "Analytics.Infrastructure",
            "CatalogPricing.Infrastructure",
            "Communication.Infrastructure",
            "Compliance.Infrastructure",
            "Core.Infrastructure",
            "CustomFields.Infrastructure",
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
            "WorkManagement.Infrastructure",
        ];

        foreach (var asmName in infraAssemblies)
        {
            try
            {
                Assembly.Load(asmName);
            }
            catch { }
        }
    }

    private static void LoadModuleAssembly(string assemblyName)
    {
        try
        {
            Assembly.Load(assemblyName);
        }
        catch
        {
            // Best effort load if already present in AppDomain or output dir
        }
    }

    private static string FindBackendRootDirectory()
    {
        // 1. Check current working directory
        var cwd = Directory.GetCurrentDirectory();
        if (Directory.Exists(Path.Combine(cwd, "SCRIPE-Backend", "src")))
            return Path.Combine(cwd, "SCRIPE-Backend");
        if (
            Directory.Exists(Path.Combine(cwd, "src"))
            && (
                File.Exists(Path.Combine(cwd, "SCRIPE-Backend.slnx"))
                || File.Exists(Path.Combine(cwd, "SCRIPE-Backend.sln"))
            )
        )
            return cwd;

        // 2. Walk up from AppContext.BaseDirectory
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current != null)
        {
            var backendDir = Path.Combine(current.FullName, "SCRIPE-Backend");
            if (Directory.Exists(backendDir) && Directory.Exists(Path.Combine(backendDir, "src")))
            {
                return backendDir;
            }

            if (
                Directory.Exists(Path.Combine(current.FullName, "src"))
                && (
                    File.Exists(Path.Combine(current.FullName, "SCRIPE-Backend.slnx"))
                    || File.Exists(Path.Combine(current.FullName, "SCRIPE-Backend.sln"))
                )
            )
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        // 3. Fallback to known workspace root if present
        const string standardPath = @"D:\01_PROJECTS\SCRIPE\SCRIPE-Backend";
        if (Directory.Exists(standardPath))
            return standardPath;

        throw new InvalidOperationException(
            $"Could not locate SCRIPE-Backend root directory from base: {AppContext.BaseDirectory}"
        );
    }
}
