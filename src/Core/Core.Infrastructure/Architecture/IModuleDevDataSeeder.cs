namespace Core.Infrastructure.Architecture;

/// <summary>
/// Contract for modules to declare their development/test data seeder.
/// Auto-discovered via DI and executed by DevDataSeederRunner when dev seeding is requested (--seed-dev).
/// </summary>
public interface IModuleDevDataSeeder
{
    /// <summary>
    /// The module name (e.g., "Identity", "Entitlements", "OrganizationCore", "PartyKernel", "Venue", "CustomFields", "Finance").
    /// </summary>
    string ModuleName { get; }

    /// <summary>
    /// Seeding order. Lower orders execute first to satisfy foreign-key and cross-module dependencies.
    /// Recommended orders:
    ///   - Identity: 10
    ///   - Entitlements: 20
    ///   - OrganizationCore: 30
    ///   - PartyKernel: 40
    ///   - Venue: 50
    ///   - CustomFields: 60
    ///   - Finance: 70
    /// </summary>
    int Order { get; }

    /// <summary>
    /// Seeds realistic dev/test data for the module.
    /// Must be idempotent: skips or updates records if they already exist.
    /// </summary>
    Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default);
}
