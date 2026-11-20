namespace Core.Infrastructure.Architecture;

/// <summary>
/// Contract for modules to declare their production baseline database seeder.
/// Discovered via DI and executed by <c>DatabaseSeeder</c> during startup or <c>scripe db seed</c>.
/// Responsible for applying pending module migrations and idempotently seeding production reference/catalog data.
/// Development/UAT sample data must implement <see cref="IModuleDevDataSeeder"/> instead.
/// </summary>
public interface IModuleSeeder
{
    /// <summary>Gets the canonical module name used for selective seeding (<c>--seed-module</c>) and deterministic ordering.</summary>
    string ModuleName { get; }

    /// <summary>Gets the execution order relative to other module seeders (lower values run first).</summary>
    int Order { get; }

    /// <summary>Applies pending migrations and idempotently seeds baseline production data for the module.</summary>
    Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default);
}
