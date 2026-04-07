using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Identity module seeder — registered via DI, invoked by the CLI seed runner.
/// Replaces the need for hardcoded seeder calls in Program.cs.
/// Order = 0 because Identity must seed first (permissions, roles, super admin).
/// </summary>
public class IdentityModuleSeeder : IModuleSeeder
{
    public string ModuleName => "Identity";
    public int Order => 0;

    public async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        logger.LogInformation("Applying pending Identity migrations...");
        await context.Database.MigrateAsync(ct);

        logger.LogInformation("Running Identity production seeders...");

        // 1. Guardian triggers (idempotent — CREATE OR REPLACE)
        await GuardianTriggerSeeder.EnsureAsync(context, logger, ct);

        // 2. Permissions — smart sync
        var allPermissions = await PermissionSeeder.SyncAsync(context, logger, ct);

        // 3. Roles + Super Admin — smart recovery
        await RoleAndAdminSeeder.SyncAsync(context, passwordHasher, allPermissions, logger, ct);

        // 4. Menu Items — seed once
        await MenuItemSeeder.SeedIfEmptyAsync(context, logger, ct);

        // 5. Message Templates — seed once
        await MessageTemplateSeeder.SeedIfEmptyAsync(context, logger, ct);

        // 6. Login Themes — seed once
        await LoginThemeSeeder.SeedIfEmptyAsync(context, logger, ct);

        // 7. Dashboard Presets — seed once
        await DashboardPresetSeeder.SeedIfEmptyAsync(context, logger, ct);

        logger.LogInformation("Identity seeding complete ✅");
    }

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        // Ensure production seeding ran first
        await SeedAsync(serviceProvider, ct);

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        // Re-fetch permissions for DevSeeder
        var allPermissions = await context.Set<Identity.Domain.Entities.Permission>().ToListAsync(ct);

        logger.LogInformation("Running Identity DevSeeder (fake/test data)...");
        await DevSeeder.SeedAsync(context, passwordHasher, allPermissions, logger, ct);
    }
}
