using System.Reflection;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Core.Application.Tests.Idempotency;

/// <summary>
/// Cross-provider EF Core model snapshot consistency verification and assembly discovery
/// helpers for durable idempotency migration checks.
/// </summary>
public sealed partial class IdempotencyMigrationPresenceTests
{
    /// <summary>
    /// Verifies that all 19 registered receipt DbContexts across SQL Server, Oracle, and
    /// PostgreSQL build with zero pending unmigrated model changes against their snapshots.
    /// </summary>
    [Fact]
    public void AllRegisteredDbContexts_AcrossAllThreeProviders_HaveConsistentModelSnapshots_WithZeroPendingModelChanges()
    {
        var services = CreateRegisteredModuleServices();
        var sp = services.BuildServiceProvider();
        var registrations = sp.GetServices<ModuleReceiptRegistration>().ToList();
        Assert.NotEmpty(registrations);
        Assert.Equal(20, registrations.Count);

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

        Assert.True(
            pendingChangesReports.Count == 0,
            string.Join(Environment.NewLine, pendingChangesReports)
        );
        Assert.Equal(20 * 3, testedCombinationsCount); // Exactly 60 verified provider-context combinations
    }

    private static void EnsureAllInfrastructureAssembliesLoaded()
    {
        string[] infraAssemblies =
        [
            "Academy.Infrastructure",
            "Analytics.Infrastructure",
            "CatalogPricing.Infrastructure",
            "Communication.Infrastructure",
            "Compliance.Infrastructure",
            "Core.Infrastructure",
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
