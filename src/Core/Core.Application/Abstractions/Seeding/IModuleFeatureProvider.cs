namespace Core.Application.Abstractions.Seeding;

/// <summary>
/// Contract for modules to declare their own feature/entitlement definitions.
/// Implement in the Entitlements module (or any future module that owns features).
/// Registered as Singleton; discovered by FeatureSeeder at startup.
///
/// Usage:
///   services.AddSingleton&lt;IModuleFeatureProvider, EntitlementsFeatureProvider&gt;();
/// </summary>
public interface IModuleFeatureProvider
{
    /// <summary>
    /// The module name owning these feature definitions.
    /// </summary>
    string ModuleName { get; }

    /// <summary>
    /// Returns all feature definitions owned by this module.
    /// Must be deterministic and side-effect free.
    /// </summary>
    IReadOnlyList<FeatureDefinition> GetFeatures();
}
