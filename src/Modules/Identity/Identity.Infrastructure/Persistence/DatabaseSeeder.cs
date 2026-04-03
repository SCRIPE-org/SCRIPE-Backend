using Identity.Application.Abstractions;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Database seeder orchestrator — runs on application startup.
///
/// Seeding strategy:
///   1. Guardian Triggers  → always idempotent (CREATE OR REPLACE)
///   2. Permissions         → SMART SYNC (insert new, update existing, re-create deleted)
///   3. Roles + Super Admin → SMART RECOVERY (re-create if deleted, fix missing assignments)
///   4. Menu Items          → SEED ONCE (only if table is empty)
///   5. Message Templates   → SEED ONCE (only if table is empty)
///
/// Individual seeders live in the Seeding/ folder for readability.
/// </summary>
public class DatabaseSeeder : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DatabaseSeeder> _logger;
    private readonly IHostEnvironment _environment;

    public DatabaseSeeder(
        IServiceProvider serviceProvider,
        ILogger<DatabaseSeeder> logger,
        IHostEnvironment environment
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _environment = environment;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        // Apply pending migrations
        await context.Database.MigrateAsync(cancellationToken);

        _logger.LogInformation("Starting database seeding...");

        // 1. Guardian triggers (idempotent — CREATE OR REPLACE)
        await GuardianTriggerSeeder.EnsureAsync(context, _logger, cancellationToken);

        // 2. Permissions — smart sync (new → insert, existing → update, missing → re-create)
        var allPermissions = await PermissionSeeder.SyncAsync(context, _logger, cancellationToken);

        // 3. Roles + Super Admin — smart recovery (re-create if deleted, fix assignments)
        await RoleAndAdminSeeder.SyncAsync(
            context,
            passwordHasher,
            allPermissions,
            _logger,
            cancellationToken
        );

        // 4. Menu Items — seed once (only if table is empty)
        await MenuItemSeeder.SeedIfEmptyAsync(context, _logger, cancellationToken);

        // 5. Message Templates — seed once (only if table is empty)
        await MessageTemplateSeeder.SeedIfEmptyAsync(context, _logger, cancellationToken);

        // 6. Login Themes — seed once (only if table is empty)
        await LoginThemeSeeder.SeedIfEmptyAsync(context, _logger, cancellationToken);

        // 7. Dashboard Presets — seed once (only if table is empty)
        await DashboardPresetSeeder.SeedIfEmptyAsync(context, _logger, cancellationToken);

        // 6. Dev-only seeder — DISABLED (uncomment to seed massive dev data)
        // if (_environment.IsDevelopment())
        // {
        //     _logger.LogInformation("Development environment detected — running DevSeeder...");
        //     await DevSeeder.SeedAsync(
        //         context,
        //         passwordHasher,
        //         allPermissions,
        //         _logger,
        //         cancellationToken
        //     );
        // }

        _logger.LogInformation("Database seeding complete");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
