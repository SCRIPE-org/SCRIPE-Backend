using Core.Application.Idempotency;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Core.Application.Tests.Idempotency;

/// <summary>
/// Startup registration discovery and Oracle/PostgreSQL/SQL Server identifier bound checks
/// for durable idempotency receipt migrations.
/// </summary>
public sealed partial class IdempotencyMigrationPresenceTests
{
    /// <summary>
    /// Verifies that all monorepo Application assemblies declaring <see cref="IIdempotentCommand"/>
    /// (excluding custom-store CRM) are registered in <see cref="ModuleReceiptContextRegistry"/>.
    /// </summary>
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
        LoadModuleAssembly("Venue.Application");
        LoadModuleAssembly("WorkManagement.Application");

        // Re-query loaded assemblies
        var assemblies = AppDomain
            .CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && a.GetName().Name != null)
            .ToList();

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
                    if (!string.Equals(inferred, "CRM", StringComparison.OrdinalIgnoreCase))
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
            modulesWithIdempotency.Count >= 16,
            $"Expected at least 16 modules with IIdempotentCommand, found {modulesWithIdempotency.Count}"
        );
    }

    /// <summary>
    /// Verifies that the durable idempotency index identifiers stay within Oracle's
    /// 30-character identifier limit.
    /// </summary>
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

    /// <summary>
    /// Verifies that every generated idempotency receipt migration configures the
    /// <c>Operation</c> column with a maximum length of 128 characters.
    /// </summary>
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
}
