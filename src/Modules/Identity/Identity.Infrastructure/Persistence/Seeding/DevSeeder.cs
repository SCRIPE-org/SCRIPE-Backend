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
    /// <summary>
    /// Seeds development data by delegating to <see cref="IdentityDevDataSeeder"/>.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="passwordHasher">The password hasher service.</param>
    /// <param name="allPermissions">All seeded system permissions.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous seeding operation.</returns>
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
