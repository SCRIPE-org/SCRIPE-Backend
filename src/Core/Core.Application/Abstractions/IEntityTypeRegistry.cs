namespace Core.Application.Abstractions;

/// <summary>
/// A single registered entity-type entry. Provides a stable, cross-module key
/// (e.g. "party.person", "hrms.staff-member") plus display metadata, the
/// owning module, and the permission resource that guards this entity type's
/// data (including its custom-field values) — e.g. "party-people", so a
/// value read/write authorizes against "party-people.view"/".update", never
/// against Custom Fields' own admin permission.
/// </summary>
public sealed class EntityTypeItem
{
    public string Key { get; }
    public string OwningModule { get; }
    public string DisplayNameEn { get; }
    public string DisplayNameAr { get; }
    public string PermissionResource { get; }

    public EntityTypeItem(
        string key, string owningModule, string displayNameEn, string displayNameAr, string permissionResource)
    {
        Key = key;
        OwningModule = owningModule;
        DisplayNameEn = displayNameEn;
        DisplayNameAr = displayNameAr;
        PermissionResource = permissionResource;
    }
}

/// <summary>
/// Centralized registry of stable cross-module entity-type keys.
/// Modules self-register their entity types at startup via
/// <see cref="IEntityTypeCatalog"/>. Consumers (audit, external references,
/// WorkManagement, Analytics, CustomFields) resolve/validate keys here rather
/// than hard-coding entity-type strings. Registered as a singleton.
/// </summary>
public interface IEntityTypeRegistry
{
    /// <summary>
    /// Register an entity type. Idempotent; first registration of a key wins.
    /// </summary>
    /// <param name="permissionResource">
    /// The permission resource that guards this entity type's own data (e.g.
    /// "party-people"). Required and validated non-empty — a registration that
    /// omits it fails startup rather than defaulting to a permissive resource.
    /// </param>
    void Register(string key, string owningModule, string displayNameEn, string displayNameAr, string permissionResource);

    /// <summary>True when the key is a registered, valid entity type.</summary>
    bool IsRegistered(string key);

    /// <summary>Resolve a single entity type, or null when unknown.</summary>
    EntityTypeItem? Get(string key);

    /// <summary>All registered entity types, ordered by owning module then key.</summary>
    IReadOnlyList<EntityTypeItem> GetAll();
}

/// <summary>
/// Implemented by each module to declare the entity types it owns.
/// Discovered at startup and invoked once against the shared
/// <see cref="IEntityTypeRegistry"/> (same auto-discovery pattern as
/// IWebhookEventCatalog).
/// </summary>
public interface IEntityTypeCatalog
{
    void Register(IEntityTypeRegistry registry);
}
