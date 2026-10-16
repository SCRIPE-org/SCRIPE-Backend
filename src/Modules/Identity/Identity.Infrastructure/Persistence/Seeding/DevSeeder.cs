using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder facade.
/// Superseded by the modular <see cref="IdentityDevDataSeeder"/> and <see cref="DevDataSeederRunner"/>.
/// Maintained for backward compatibility with callers invoking DevSeeder.SeedAsync.
/// </summary>
public static class DevSeeder
{
    public static async Task SeedAsync(
        IdentityDbContext context,
        IPasswordHasher passwordHasher,
        List<Permission> allPermissions,
        ILogger logger,
        CancellationToken ct
    )
    {
        logger.LogInformation("DevSeeder: Delegating to modular IdentityDevDataSeeder...");
        var seeder = new IdentityDevDataSeeder();
        
        // Build an internal service provider adapter if called statically
        var services = new ServiceCollection();
        services.AddSingleton(context);
        services.AddSingleton(passwordHasher);
        services.AddLogging();
        using var sp = services.BuildServiceProvider();

        await seeder.SeedDevAsync(sp, ct);
    }
}
