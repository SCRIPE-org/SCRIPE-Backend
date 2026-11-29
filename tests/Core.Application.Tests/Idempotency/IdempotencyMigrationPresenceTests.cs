using Academy.Infrastructure.Persistence;
using Analytics.Infrastructure.Persistence;
using CatalogPricing.Infrastructure.Persistence;
using Communication.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence;
using Core.Application.Idempotency;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence;
using Marketplace.Infrastructure.Persistence;
using Media.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrganizationCore.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence;
using Plugins.Infrastructure.Persistence;
using Venue.Infrastructure.Persistence;
using WorkManagement.Infrastructure.Persistence;
using Xunit;

namespace Core.Application.Tests.Idempotency;

/// <summary>
/// Architectural and generic verification test suite:
/// 1. Proves every DbContext registered via services.AddModuleReceiptContext&lt;TContext&gt;(moduleName)
///    has migration files on disk (*IdempotencyReceipts.cs) across all 3 database providers (SqlServer, Oracle, PostgreSql).
/// 2. Proves IdempotencyStartupValidator executes with zero missing receipt contexts across all monorepo modules.
/// 3. Validates Oracle &lt;= 30-char index identifier limits, Operation &lt;= 128-char bounds, and zero pending model changes.
/// </summary>
public sealed partial class IdempotencyMigrationPresenceTests
{
    private static readonly string[] RequiredProviders = ["SqlServer", "Oracle", "PostgreSql"];

    private static IServiceCollection CreateRegisteredModuleServices()
    {
        var services = new ServiceCollection();

        // Register all module receipt contexts as configured across monorepo infrastructure
        services.AddModuleReceiptContext<AcademyDbContext>("Academy");
        services.AddModuleReceiptContext<AnalyticsDbContext>("Analytics");
        services.AddModuleReceiptContext<CatalogPricingDbContext>("CatalogPricing");
        services.AddModuleReceiptContext<CommunicationDbContext>("Communication");
        services.AddModuleReceiptContext<ComplianceDbContext>("Compliance");
        services.AddModuleReceiptContext<CoreDbContext>("Core");
        services.AddModuleReceiptContext<CustomFieldsDbContext>("CustomFields");
        services.AddModuleReceiptContext<DataTransferDbContext>("DataTransfer");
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
        services.AddModuleReceiptContext<VenueDbContext>("Venue");
        services.AddModuleReceiptContext<WorkManagementDbContext>("WorkManagement");

        return services;
    }

    /// <summary>
    /// Verifies that all 19 registered receipt DbContexts have idempotency receipt schema migrations
    /// across SQL Server, Oracle, and PostgreSQL with required table and index definitions.
    /// </summary>
    [Fact]
    public void EveryRegisteredDbContext_HasIdempotencyReceiptSchema_OnDisk_ForAllThreeProviders()
    {
        var services = CreateRegisteredModuleServices();
        var sp = services.BuildServiceProvider();

        var registrations = sp.GetServices<ModuleReceiptRegistration>().ToList();
        Assert.NotEmpty(registrations);
        Assert.Equal(20, registrations.Count); // 19 modules + Core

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

                // A receipt table can be created by its own migration or the module's initial migration.
                var migrationFiles = Directory
                    .GetFiles(migrationsDir, "*.cs")
                    .Where(f => !f.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))
                    .Where(f =>
                        !f.EndsWith("DbContextModelSnapshot.cs", StringComparison.OrdinalIgnoreCase)
                    )
                    .ToList();

                var receiptMigrationContent = string.Join(
                    Environment.NewLine,
                    migrationFiles.Select(File.ReadAllText)
                );
                var normalizedMigrationContent = new string(
                    receiptMigrationContent.Where(char.IsLetterOrDigit).ToArray()
                );

                if (
                    !normalizedMigrationContent.Contains(
                        "IdempotencyReceipts",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    failureReports.Add(
                        $"[{moduleName} - {contextType.Name}] No migration creates the IdempotencyReceipts table for provider '{provider}' in {migrationsDir}"
                    );
                    continue;
                }

                if (
                    !receiptMigrationContent.Contains(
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
                    !receiptMigrationContent.Contains(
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

        // Assert zero missing receipt schemas across all 19 contexts * 3 providers = 57 providers
        Assert.Empty(failureReports);
        Assert.Equal(20 * 3, verifiedMigrationsCount); // Exactly 60 verified provider migrations
    }

    /// <summary>
    /// Verifies that <see cref="IdempotencyStartupValidator"/> throws a descriptive
    /// <see cref="InvalidOperationException"/> when a module declaring idempotent commands
    /// omits receipt DbContext registration.
    /// </summary>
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
}
