using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using CustomFields.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Persistence;

/// <summary>
/// CustomFields module seeder — registered via DI, invoked by the CLI seed runner.
/// Implements IModuleSeeder so the CLI can discover and run seeders automatically.
///
/// To add custom seeding logic:
///   1. Create seeder classes in the Seeding/ folder
///   2. Call them from SeedAsync() below
///   3. No changes needed in Program.cs — it's fully auto-wired!
/// </summary>
public class CustomFieldsModuleSeeder : IModuleSeeder
{
    public string ModuleName => "CustomFields";
    public int Order => 100; // Runs after Identity (0) and Entitlements (10)

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("CustomFieldsSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CustomFieldsDbContext>();

        logger.LogInformation("Applying pending CustomFields migrations...");
        await context.Database.MigrateAsync(ct);

        // Platform option sets built from the vendored ISO 3166-1, ISO 4217 and BCP 47 catalogs.
        // Reconciling rather than insert-if-empty, so a later data revision lands on every existing
        // deployment instead of only on fresh ones — see PlatformOptionSetSeeder for the rules.
        var clock = scope.ServiceProvider.GetService<IDateTimeProvider>();
        await PlatformOptionSetSeeder.SeedAsync(
            context,
            clock?.UtcNow ?? DateTime.UtcNow,
            logger,
            ct
        );

        // Backfill cryptographic keys for existing tenants that do not have one yet
        var provisioner = scope.ServiceProvider.GetService<ITenantCryptographicProvisioner>();
        var tenantResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();
        if (provisioner != null && tenantResolver != null)
        {
            var tenants = await tenantResolver.SearchAsync(null, 1000, ct);
            foreach (var tenant in tenants)
            {
                var hasKey = await context
                    .CustomFieldTenantEncryptionKeys.IgnoreQueryFilters()
                    .AnyAsync(k => k.TenantId == tenant.Id, ct);

                if (!hasKey)
                {
                    logger.LogInformation(
                        "Auto-provisioning missing encryption key for tenant {TenantCode} ({TenantId})...",
                        tenant.Code,
                        tenant.Id
                    );
                    await provisioner.ProvisionTenantKeyAsync(tenant.Id, tenant.Code, ct);
                }
            }
        }

        logger.LogInformation("CustomFields seeding complete ✅");
    }

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        await SeedAsync(serviceProvider, ct);
        var devSeeder = serviceProvider
            .GetServices<IModuleDevDataSeeder>()
            .FirstOrDefault(s =>
                s.ModuleName.Equals(ModuleName, StringComparison.OrdinalIgnoreCase)
            );
        if (devSeeder != null)
        {
            await devSeeder.SeedDevAsync(serviceProvider, ct);
        }
    }
}
