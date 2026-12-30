using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Services;

/// <summary>
/// Thread-safe singleton registry of cross-module entity-type keys.
/// Modules call Register() at startup (via IEntityTypeCatalog) to declare
/// the entity types they own.
/// </summary>
public sealed class EntityTypeRegistry : IEntityTypeRegistry
{
    private readonly ConcurrentDictionary<string, EntityTypeItem> _types = new(
        StringComparer.OrdinalIgnoreCase
    );

    public void Register(
        string key,
        string owningModule,
        string displayNameEn,
        string displayNameAr,
        string permissionResource,
        bool hasFrontendScreen = true
    )
    {
        if (string.IsNullOrWhiteSpace(permissionResource))
        {
            throw new ArgumentException(
                $"Entity type '{key}' registered by '{owningModule}' must supply a non-empty "
                    + "permissionResource (the permission resource, e.g. \"person-profiles\", that guards "
                    + "reads/writes on this entity type's custom-field values). See "
                    + "reports/SCRIPE_CustomFields_Platform_Capability_Design_2026-08-10.md §5.4.",
                nameof(permissionResource)
            );
        }

        _types.TryAdd(
            key,
            new EntityTypeItem(
                key,
                owningModule,
                displayNameEn,
                displayNameAr,
                permissionResource,
                hasFrontendScreen
            )
        );
    }

    public bool IsRegistered(string key) =>
        !string.IsNullOrWhiteSpace(key) && _types.ContainsKey(key);

    public EntityTypeItem? Get(string key) =>
        !string.IsNullOrWhiteSpace(key) && _types.TryGetValue(key, out var item) ? item : null;

    public IReadOnlyList<EntityTypeItem> GetAll() =>
        _types
            .Values.OrderBy(t => t.OwningModule, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
}

/// <summary>
/// Discovers and invokes all registered <see cref="IEntityTypeCatalog"/> implementations.
/// Must be called after WebApplication.Build() so the singleton registry is resolved
/// from the final container.
/// </summary>
public static class EntityTypeCatalogInitializer
{
    public static void InitializeEntityTypeCatalogs(this IServiceProvider services)
    {
        var registry = services.GetRequiredService<IEntityTypeRegistry>();
        foreach (var catalog in services.GetServices<IEntityTypeCatalog>())
        {
            catalog.Register(registry);
        }
    }
}
