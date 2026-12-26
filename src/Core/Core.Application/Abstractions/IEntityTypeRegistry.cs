namespace Core.Application.Abstractions;

/// <summary>
/// A single registered entity-type entry. Provides a stable, cross-module key
/// (e.g. "contacts.person", "hrms.staff-member") plus display metadata, the
/// owning module, and the permission resource that guards this entity type's
/// data (including its custom-field values) — e.g. "person-profiles", so a
/// value read/write authorizes against "person-profiles.view"/".update", never
/// against Custom Fields' own admin permission.
/// </summary>
public sealed class EntityTypeItem
{
    public string Key { get; }
    public string OwningModule { get; }
    public string DisplayNameEn { get; }
    public string DisplayNameAr { get; }
    public string PermissionResource { get; }

    /// <summary>
    /// False when no frontend screen renders this entity type's custom fields
    /// yet. See <see cref="IEntityTypeRegistry.Register"/> for the full contract
    /// — this exists so the Custom Fields admin can warn before an admin
    /// defines a field that would render nowhere.
    /// </summary>
    public bool HasFrontendScreen { get; }

    public EntityTypeItem(
        string key,
        string owningModule,
        string displayNameEn,
        string displayNameAr,
        string permissionResource,
        bool hasFrontendScreen = true
    )
    {
        Key = key;
        OwningModule = owningModule;
        DisplayNameEn = displayNameEn;
        DisplayNameAr = displayNameAr;
        PermissionResource = permissionResource;
        HasFrontendScreen = hasFrontendScreen;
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
    /// "person-profiles"). Required and validated non-empty — a registration that
    /// omits it fails startup rather than defaulting to a permissive resource.
    /// </param>
    /// <param name="hasFrontendScreen">
    /// Whether a frontend screen actually renders this entity type's custom
    /// fields today. Pass <c>false</c> for an entity that is registered and
    /// fully functional over the values API but has no create/edit form wired
    /// to it yet — the Custom Fields admin groups those separately and warns
    /// before an admin defines a field that would render nowhere.
    ///
    /// Defaults to <c>true</c> because that is correct for the common path:
    /// a module scaffolded by <c>scripe new-module</c>/<c>new-feature</c>
    /// emits its registration and its ListView together, so a generated
    /// entity always has a screen. Flip an existing entry to <c>true</c> the
    /// day its screen ships — the entry is the single source of truth for
    /// this, deliberately not a separate frontend list that would silently
    /// go stale.
    /// </param>
    void Register(
        string key,
        string owningModule,
        string displayNameEn,
        string displayNameAr,
        string permissionResource,
        bool hasFrontendScreen = true
    );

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
