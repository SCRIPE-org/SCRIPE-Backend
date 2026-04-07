namespace Core.Infrastructure.Architecture;

/// <summary>
/// Interface for module-scoped database seeding.
/// Each module implements this to provide its own seeding logic.
/// Seeders are resolved from DI and executed by the CLI seed command.
///
/// Usage: Register in module's DependencyInjection.cs:
///   services.AddSingleton&lt;IModuleSeeder, MyModuleSeeder&gt;();
/// </summary>
public interface IModuleSeeder
{
    /// <summary>
    /// Display name of the module this seeder belongs to (e.g., "Identity", "Entitlements").
    /// Used for filtering via --seed-module flag.
    /// </summary>
    string ModuleName { get; }

    /// <summary>
    /// Execution order — lower values run first.
    /// Identity = 0 (must seed first — permissions, roles, etc.)
    /// Entitlements = 10
    /// Other modules = 100+
    /// </summary>
    int Order { get; }

    /// <summary>
    /// Run production seeders (migrations, permissions, roles, etc.).
    /// Called when: nexora db seed
    /// </summary>
    Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default);

    /// <summary>
    /// Run development seeders (fake users, test data, etc.).
    /// Called when: nexora db seed --dev
    /// </summary>
    Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default);
}
