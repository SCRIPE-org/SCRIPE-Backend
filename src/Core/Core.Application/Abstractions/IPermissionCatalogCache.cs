using Core.Application.Abstractions.Seeding;

namespace Core.Application.Abstractions;

/// <summary>
/// Read-only in-memory catalog of all declared <see cref="PermissionDefinition"/> metadata
/// compiled from registered <see cref="IModulePermissionProvider"/> implementations.
/// Enables fast runtime lookups for multi-feature (<c>RequiredAnyFeatures</c>) gates,
/// explicit global availability, and module ownership without altering database table schemas.
/// </summary>
public interface IPermissionCatalogCache
{
    /// <summary>Gets all declared permission definitions across registered providers.</summary>
    IReadOnlyCollection<PermissionDefinition> GetAll();

    /// <summary>Looks up a declared permission by canonical code (<c>resource.action</c>).</summary>
    PermissionDefinition? GetByCode(string permissionCode);

    /// <summary>
    /// Gets the effective feature flag keys associated with <paramref name="permissionCode"/>.
    /// Empty when the permission is globally available or unknown.
    /// </summary>
    IReadOnlyList<string> GetRequiredFeatures(string permissionCode);

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="permissionCode"/> explicitly declares
    /// <see cref="PermissionDefinition.IsGloballyAvailable"/>.
    /// </summary>
    bool IsGloballyAvailable(string permissionCode);

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="permissionCode"/> is restricted to
    /// platform-host operations (<see cref="PermissionDefinition.PlatformOnly"/>).
    /// </summary>
    bool IsPlatformOnly(string permissionCode);

    /// <summary>
    /// Evaluates whether <paramref name="permissionCode"/> is satisfied against the provided
    /// tenant/effective feature value dictionary. Fails closed when the permission is unknown
    /// or none of its effective required features evaluate to <c>"true"</c>.
    /// </summary>
    bool IsFeatureSatisfied(
        string permissionCode,
        IReadOnlyDictionary<string, string>? effectiveFeatures
    );
}
