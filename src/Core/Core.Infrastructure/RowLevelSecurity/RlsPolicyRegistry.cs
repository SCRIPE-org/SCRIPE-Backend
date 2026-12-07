using Core.Domain.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Describes a single parent foreign-key hop used by <see cref="RlsTableTier.ChildParentScoped"/>
/// tables whose tenant ownership is inherited through a parent entity.
/// </summary>
/// <param name="ParentEntityClrName">Simple CLR name of the parent entity in the same DbContext model.</param>
/// <param name="ForeignKeyClrName">CLR property name of the foreign key on the child entity.</param>
/// <param name="ParentKeyClrName">CLR property name of the referenced key on the parent entity (usually <c>Id</c>).</param>
public sealed record RlsParentHopSpec(
    string ParentEntityClrName,
    string ForeignKeyClrName,
    string ParentKeyClrName = "Id"
);

/// <summary>
/// Declarative Row-Level Security classification record for an EF Core mapped entity.
/// </summary>
/// <param name="EntityClrName">Simple CLR type name of the entity (without namespace or generic arity suffix).</param>
/// <param name="ModuleName">Canonical SCRIPE module owning the entity (or <c>*</c> for shared per-DbContext infrastructure entities).</param>
/// <param name="Tier">Assigned <see cref="RlsTableTier"/> classification.</param>
/// <param name="TenantIdColumnClrName">CLR property name carrying the tenant identifier (typically <c>TenantId</c>), or <c>null</c> when none exists.</param>
/// <param name="GlobalFlagClrName">Optional boolean CLR property name gating inherited global reads (for example, <c>IsGloballyAvailable</c> on <c>CustomField</c>).</param>
/// <param name="AllowSovereignHomeTenant">True when authenticated sovereign accounts may also read/update rows matching <c>home_tenant_id</c> during cross-tenant drill-down.</param>
/// <param name="ParentTableEntityClrName">Direct parent entity CLR name for <see cref="RlsTableTier.ChildParentScoped"/> tables.</param>
/// <param name="ForeignKeyClrName">Foreign key CLR property name on the child entity pointing to <paramref name="ParentTableEntityClrName"/>.</param>
/// <param name="ParentKeyClrName">Referenced key CLR property name on <paramref name="ParentTableEntityClrName"/> (default <c>Id</c>).</param>
/// <param name="PlatformEmptyGuidScoped">True for platform infrastructure tables that represent platform scope using <see cref="Guid.Empty"/> instead of <c>NULL</c>.</param>
/// <param name="AdditionalParentHops">Optional subsequent hops when the immediate parent does not carry <c>TenantId</c> directly (for example, <c>AppSubmission -&gt; AppListing -&gt; DeveloperProfile</c>).</param>
/// <param name="SecondaryParent">Optional alternative parent hop for dual-owner identity child tables (for example, <c>ExternalLogin</c> belonging to either <c>Admin</c> or <c>User</c>).</param>
/// <param name="AllowPlatformScope">True when platform-scoped operators without drill-down may access child rows (for example, marketplace review moderation).</param>
/// <param name="Notes">Optional architectural rationale or audit note.</param>
/// <param name="InheritParentGlobalRead">For <see cref="RlsTableTier.ChildParentScoped"/> tables whose parent allows global/published reads, controls whether the child inherits read visibility on global/published parent rows (default <c>true</c>; set <c>false</c> for private child records such as <c>RetentionExecution</c>, <c>AppSubmission</c>, and <c>AppReviewTask</c>).</param>
/// <param name="PublicReadFlagClrName">Optional CLR property name enabling public/storefront read visibility regardless of owning tenant (for example, <c>IsPublished</c> on <c>AppListing</c> or <c>Status</c> on <c>PluginDefinition</c>).</param>
/// <param name="PublicReadIntValue">When <paramref name="PublicReadFlagClrName"/> is an integer/enum column rather than boolean, the exact integer value permitting public read (for example, <c>4</c> for <c>PluginStatus.Published</c>).</param>
public sealed record RlsEntityPolicySpec(
    string EntityClrName,
    string ModuleName,
    RlsTableTier Tier,
    string? TenantIdColumnClrName = "TenantId",
    string? GlobalFlagClrName = null,
    bool AllowSovereignHomeTenant = false,
    string? ParentTableEntityClrName = null,
    string? ForeignKeyClrName = null,
    string? ParentKeyClrName = null,
    bool PlatformEmptyGuidScoped = false,
    IReadOnlyList<RlsParentHopSpec>? AdditionalParentHops = null,
    RlsParentHopSpec? SecondaryParent = null,
    bool AllowPlatformScope = false,
    string? Notes = null,
    bool InheritParentGlobalRead = true,
    string? PublicReadFlagClrName = null,
    int? PublicReadIntValue = null
);

/// <summary>
/// Resolved physical database metadata for a single parent-join hop extracted directly from a compiled EF Core <see cref="IModel"/>.
/// </summary>
public sealed record ResolvedRlsParentHop(
    string ParentEntityClrName,
    string ParentSchema,
    string ParentTableName,
    string FkColumnName,
    string ParentKeyColumnName,
    string? ParentTenantColumnName,
    bool ParentTenantColumnNullable,
    RlsTableTier ParentTier,
    bool ParentAllowSovereignHomeTenant,
    string? ParentGlobalFlagColumnName,
    string? FkColumnStoreType = null,
    bool IsFkColumnNullable = false,
    string? ParentPublicReadColumnName = null,
    int? ParentPublicReadIntValue = null
);

/// <summary>
/// Resolved physical table and column metadata for an EF-mapped entity, extracted strictly from the
/// compiled provider EF Core <see cref="IModel"/> via <see cref="StoreObjectIdentifier.Table(string, string?)"/>.
/// </summary>
public sealed record ResolvedRlsTableSpec(
    RlsEntityPolicySpec Spec,
    string ModuleName,
    string Schema,
    string TableName,
    string? TenantColumnName,
    bool IsTenantColumnNullable,
    string? GlobalFlagColumnName,
    string? ParentSchema,
    string? ParentTableName,
    string? FkColumnName,
    string? ParentKeyColumnName,
    IReadOnlyList<ResolvedRlsParentHop> ParentChain,
    ResolvedRlsParentHop? SecondaryParentHop,
    string? PublicReadColumnName = null,
    string? PublicReadColumnStoreType = null,
    string? PrimaryKeyColumnName = null,
    string? PrimaryKeyColumnStoreType = null
)
{
    /// <summary>
    /// Gets a value indicating whether this table requires database-level RLS policies.
    /// </summary>
    public bool RequiresRlsPolicy => Spec.Tier != RlsTableTier.PlatformGlobal;
}

/// <summary>
/// Central declarative Row-Level Security manifest classifying all 378 EF Core mapped physical tables
/// across all 22 SCRIPE DbContexts (Core + 21 Modules), including separate-table owned entities
/// (<c>OwnsMany</c> and <c>OwnsOne().ToTable(...)</c>), and resolving physical table/column identifiers
/// directly from compiled provider EF Core <see cref="IModel"/> metadata.
/// </summary>
public sealed class RlsPolicyRegistry
{
    /// <summary>
    /// All 22 SCRIPE DbContext module names covered by this manifest.
    /// </summary>
    public static readonly IReadOnlyList<string> AllModuleNames =
    [
        "Core",
        "Academy",
        "Analytics",
        "CatalogPricing",
        "Communication",
        "Compliance",
        "CRM",
        "CustomFields",
        "DataTransfer",
        "Entitlements",
        "Finance",
        "Hrms",
        "Identity",
        "Integrations",
        "Marketplace",
        "Media",
        "OrganizationCore",
        "PartyKernel",
        "Plugins",
        "SportsCore",
        "Venue",
        "WorkManagement",
    ];

    private static readonly Lazy<IReadOnlyList<RlsEntityPolicySpec>> LazyAllSpecs = new(
        BuildAllSpecs
    );

    private static readonly Lazy<
        Dictionary<(string Module, string Entity), RlsEntityPolicySpec>
    > LazyByModuleAndEntity = new(() =>
    {
        var dict = new Dictionary<(string Module, string Entity), RlsEntityPolicySpec>(
            ModuleEntityKeyComparer.Instance
        );
        foreach (var spec in LazyAllSpecs.Value)
        {
            dict[(spec.ModuleName, spec.EntityClrName)] = spec;
        }
        return dict;
    });

    private static readonly Lazy<Dictionary<string, RlsEntityPolicySpec>> LazyByEntity = new(() =>
    {
        var dict = new Dictionary<string, RlsEntityPolicySpec>(StringComparer.Ordinal);
        foreach (var spec in LazyAllSpecs.Value)
        {
            dict.TryAdd(spec.EntityClrName, spec);
        }
        return dict;
    });

    /// <summary>
    /// Gets the complete declarative manifest of all 378 mapped physical table RLS specifications
    /// across all 22 DbContexts (including per-module shared infrastructure and separate-table owned entities).
    /// </summary>
    public IReadOnlyList<RlsEntityPolicySpec> AllSpecs => LazyAllSpecs.Value;

    /// <summary>
    /// Resolves the <see cref="RlsEntityPolicySpec"/> for the specified EF Core <see cref="IEntityType"/>.
    /// </summary>
    /// <param name="entityType">Compiled EF Core entity metadata.</param>
    /// <returns>The matching <see cref="RlsEntityPolicySpec"/>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when an entity is not classified in the central manifest.</exception>
    public RlsEntityPolicySpec GetSpec(IEntityType entityType) =>
        GetSpec(entityType, moduleName: null);

    /// <summary>
    /// Resolves the <see cref="RlsEntityPolicySpec"/> for the specified EF Core <see cref="IEntityType"/>
    /// scoped to an optional canonical module name.
    /// </summary>
    /// <param name="entityType">Compiled EF Core entity metadata.</param>
    /// <param name="moduleName">Optional canonical module name for disambiguating shared per-DbContext tables.</param>
    /// <returns>The matching <see cref="RlsEntityPolicySpec"/>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when an entity is not classified in the central manifest.</exception>
    public RlsEntityPolicySpec GetSpec(IEntityType entityType, string? moduleName)
    {
        ArgumentNullException.ThrowIfNull(entityType);

        var clrName = GetSimpleEntityClrName(entityType);

        if (
            !string.IsNullOrWhiteSpace(moduleName)
            && LazyByModuleAndEntity.Value.TryGetValue((moduleName, clrName), out var moduleSpec)
        )
        {
            return moduleSpec;
        }

        if (LazyByEntity.Value.TryGetValue(clrName, out var spec))
        {
            return spec;
        }

        if (IsSeparateTableOwnedEntity(entityType, entityType.Model))
        {
            return BuildOwnershipInheritedSpec(entityType, moduleName);
        }

        throw new InvalidOperationException(
            $"Entity '{clrName}' (CLR: '{entityType.ClrType.FullName}') in module '{moduleName ?? "Unknown"}' "
                + "is not registered in RlsPolicyRegistry. Every EF-mapped entity must have an explicit RlsTableTier classification."
        );
    }

    /// <summary>
    /// Attempts to find a policy spec by simple CLR name and optional module name.
    /// </summary>
    public bool TryGetSpec(string entityClrName, string? moduleName, out RlsEntityPolicySpec? spec)
    {
        if (
            !string.IsNullOrWhiteSpace(moduleName)
            && LazyByModuleAndEntity.Value.TryGetValue((moduleName, entityClrName), out spec)
        )
        {
            return true;
        }

        return LazyByEntity.Value.TryGetValue(entityClrName, out spec);
    }

    /// <summary>
    /// Resolves all relational table policy specifications directly from a compiled provider EF Core
    /// <see cref="IModel"/> using <see cref="StoreObjectIdentifier.Table(string, string?)"/>.
    /// Physical schema, table, and column names are never recomputed from CLR names.
    /// </summary>
    /// <param name="model">Compiled EF Core provider model (PostgreSQL, SQL Server, or Oracle).</param>
    /// <param name="moduleName">Canonical module name owning the DbContext.</param>
    /// <returns>Deterministically ordered list of resolved physical table specifications.</returns>
    public IReadOnlyList<ResolvedRlsTableSpec> ResolveAllFromModel(IModel model, string moduleName)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);

        var allMapped = model
            .GetEntityTypes()
            .Where(et => IsMappedPhysicalTableEntity(et, model))
            .GroupBy(et =>
                (et.GetSchema() ?? model.GetDefaultSchema() ?? "public", et.GetTableName()!)
            )
            .Select(g => g.OrderBy(et => et.IsOwned()).First())
            .ToList();

        var bySimpleName = allMapped
            .GroupBy(GetSimpleEntityClrName, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var resolved = new List<ResolvedRlsTableSpec>(allMapped.Count);

        foreach (var entityType in allMapped)
        {
            var spec = GetSpec(entityType, moduleName);
            var tableName = entityType.GetTableName()!;
            var schema = entityType.GetSchema() ?? model.GetDefaultSchema() ?? "public";
            var storeObject = StoreObjectIdentifier.Table(tableName, schema);

            string? tenantColumnName = null;
            var isTenantColumnNullable = false;
            if (!string.IsNullOrWhiteSpace(spec.TenantIdColumnClrName))
            {
                var tenantProp = entityType.FindProperty(spec.TenantIdColumnClrName);
                if (tenantProp is null)
                {
                    throw new InvalidOperationException(
                        $"Entity '{spec.EntityClrName}' in module '{moduleName}' declares TenantIdColumnClrName='{spec.TenantIdColumnClrName}', "
                            + "but that property was not found in the compiled EF Core model."
                    );
                }

                tenantColumnName = tenantProp.GetColumnName(storeObject);
                isTenantColumnNullable = tenantProp.IsNullable;
            }

            string? globalFlagColumnName = null;
            if (!string.IsNullOrWhiteSpace(spec.GlobalFlagClrName))
            {
                var globalProp = entityType.FindProperty(spec.GlobalFlagClrName);
                if (globalProp is null)
                {
                    throw new InvalidOperationException(
                        $"Entity '{spec.EntityClrName}' in module '{moduleName}' declares GlobalFlagClrName='{spec.GlobalFlagClrName}', "
                            + "but that property was not found in the compiled EF Core model."
                    );
                }

                globalFlagColumnName = globalProp.GetColumnName(storeObject);
            }

            string? publicReadColumnName = null;
            string? publicReadColumnStoreType = null;
            if (!string.IsNullOrWhiteSpace(spec.PublicReadFlagClrName))
            {
                var publicProp = entityType.FindProperty(spec.PublicReadFlagClrName);
                if (publicProp is null)
                {
                    throw new InvalidOperationException(
                        $"Entity '{spec.EntityClrName}' in module '{moduleName}' declares PublicReadFlagClrName='{spec.PublicReadFlagClrName}', "
                            + "but that property was not found in the compiled EF Core model."
                    );
                }

                publicReadColumnName = publicProp.GetColumnName(storeObject);
                publicReadColumnStoreType = publicProp.GetColumnType(storeObject);
            }

            var pkProp = entityType.FindPrimaryKey()?.Properties.FirstOrDefault()
                ?? entityType.GetProperties().FirstOrDefault();
            var primaryKeyColumnName = pkProp?.GetColumnName(storeObject);
            var primaryKeyColumnStoreType = pkProp?.GetColumnType(storeObject);

            var parentChain = new List<ResolvedRlsParentHop>();
            ResolvedRlsParentHop? secondaryParentHop = null;

            if (spec.Tier == RlsTableTier.ChildParentScoped)
            {
                if (
                    string.IsNullOrWhiteSpace(spec.ParentTableEntityClrName)
                    || string.IsNullOrWhiteSpace(spec.ForeignKeyClrName)
                )
                {
                    throw new InvalidOperationException(
                        $"ChildParentScoped entity '{spec.EntityClrName}' in module '{moduleName}' must define ParentTableEntityClrName and ForeignKeyClrName."
                    );
                }

                var currentChildEntity = entityType;
                var currentChildStoreObject = storeObject;

                var hops = new List<RlsParentHopSpec>
                {
                    new(
                        spec.ParentTableEntityClrName,
                        spec.ForeignKeyClrName,
                        spec.ParentKeyClrName ?? "Id"
                    ),
                };
                if (spec.AdditionalParentHops is { Count: > 0 })
                {
                    hops.AddRange(spec.AdditionalParentHops);
                }

                foreach (var hop in hops)
                {
                    var resolvedHop = ResolveParentHop(
                        currentChildEntity,
                        currentChildStoreObject,
                        hop,
                        bySimpleName,
                        model,
                        moduleName
                    );
                    parentChain.Add(resolvedHop);

                    currentChildEntity = bySimpleName[hop.ParentEntityClrName];
                    currentChildStoreObject = StoreObjectIdentifier.Table(
                        resolvedHop.ParentTableName,
                        resolvedHop.ParentSchema
                    );
                }

                if (spec.SecondaryParent is not null)
                {
                    secondaryParentHop = ResolveParentHop(
                        entityType,
                        storeObject,
                        spec.SecondaryParent,
                        bySimpleName,
                        model,
                        moduleName
                    );
                }
            }

            var firstHop = parentChain.Count > 0 ? parentChain[0] : null;

            resolved.Add(
                new ResolvedRlsTableSpec(
                    Spec: spec,
                    ModuleName: moduleName,
                    Schema: schema,
                    TableName: tableName,
                    TenantColumnName: tenantColumnName,
                    IsTenantColumnNullable: isTenantColumnNullable,
                    GlobalFlagColumnName: globalFlagColumnName,
                    ParentSchema: firstHop?.ParentSchema,
                    ParentTableName: firstHop?.ParentTableName,
                    FkColumnName: firstHop?.FkColumnName,
                    ParentKeyColumnName: firstHop?.ParentKeyColumnName,
                    ParentChain: parentChain,
                    SecondaryParentHop: secondaryParentHop,
                    PublicReadColumnName: publicReadColumnName,
                    PublicReadColumnStoreType: publicReadColumnStoreType,
                    PrimaryKeyColumnName: primaryKeyColumnName,
                    PrimaryKeyColumnStoreType: primaryKeyColumnStoreType
                )
            );
        }

        return resolved
            .OrderBy(r => r.Schema, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.TableName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private ResolvedRlsParentHop ResolveParentHop(
        IEntityType childEntity,
        StoreObjectIdentifier childStoreObject,
        RlsParentHopSpec hop,
        Dictionary<string, IEntityType> bySimpleName,
        IModel model,
        string moduleName
    )
    {
        if (!bySimpleName.TryGetValue(hop.ParentEntityClrName, out var parentEntity))
        {
            throw new InvalidOperationException(
                $"Parent entity '{hop.ParentEntityClrName}' referenced by '{GetSimpleEntityClrName(childEntity)}' "
                    + $"was not found in module '{moduleName}' EF Core model."
            );
        }

        var fkProp = childEntity.FindProperty(hop.ForeignKeyClrName)
            ?? throw new InvalidOperationException(
                $"Foreign key property '{hop.ForeignKeyClrName}' was not found on '{GetSimpleEntityClrName(childEntity)}' in module '{moduleName}'."
            );
        var fkCol = fkProp.GetColumnName(childStoreObject)
            ?? throw new InvalidOperationException(
                $"Could not resolve physical FK column for '{GetSimpleEntityClrName(childEntity)}.{hop.ForeignKeyClrName}'."
            );

        var parentTable = parentEntity.GetTableName()!;
        var parentSchema = parentEntity.GetSchema() ?? model.GetDefaultSchema() ?? "public";
        var parentStoreObject = StoreObjectIdentifier.Table(parentTable, parentSchema);

        var parentKeyProp = parentEntity.FindProperty(hop.ParentKeyClrName)
            ?? throw new InvalidOperationException(
                $"Parent key property '{hop.ParentKeyClrName}' was not found on '{hop.ParentEntityClrName}' in module '{moduleName}'."
            );
        var parentKeyCol = parentKeyProp.GetColumnName(parentStoreObject)
            ?? throw new InvalidOperationException(
                $"Could not resolve physical parent key column for '{hop.ParentEntityClrName}.{hop.ParentKeyClrName}'."
            );

        var parentSpec = GetSpec(parentEntity, moduleName);
        string? parentTenantCol = null;
        var parentTenantNullable = false;
        if (!string.IsNullOrWhiteSpace(parentSpec.TenantIdColumnClrName))
        {
            var ptProp = parentEntity.FindProperty(parentSpec.TenantIdColumnClrName);
            if (ptProp is not null)
            {
                parentTenantCol = ptProp.GetColumnName(parentStoreObject);
                parentTenantNullable = ptProp.IsNullable;
            }
        }

        string? parentGlobalFlagCol = null;
        if (!string.IsNullOrWhiteSpace(parentSpec.GlobalFlagClrName))
        {
            var pgProp = parentEntity.FindProperty(parentSpec.GlobalFlagClrName);
            parentGlobalFlagCol = pgProp?.GetColumnName(parentStoreObject);
        }

        string? parentPublicReadCol = null;
        if (!string.IsNullOrWhiteSpace(parentSpec.PublicReadFlagClrName))
        {
            var ppProp = parentEntity.FindProperty(parentSpec.PublicReadFlagClrName);
            parentPublicReadCol = ppProp?.GetColumnName(parentStoreObject);
        }

        return new ResolvedRlsParentHop(
            ParentEntityClrName: hop.ParentEntityClrName,
            ParentSchema: parentSchema,
            ParentTableName: parentTable,
            FkColumnName: fkCol,
            ParentKeyColumnName: parentKeyCol,
            ParentTenantColumnName: parentTenantCol,
            ParentTenantColumnNullable: parentTenantNullable,
            ParentTier: parentSpec.Tier,
            ParentAllowSovereignHomeTenant: parentSpec.AllowSovereignHomeTenant,
            ParentGlobalFlagColumnName: parentGlobalFlagCol,
            FkColumnStoreType: fkProp.GetColumnType(childStoreObject),
            IsFkColumnNullable: fkProp.IsNullable,
            ParentPublicReadColumnName: parentPublicReadCol,
            ParentPublicReadIntValue: parentSpec.PublicReadIntValue
        );
    }

    /// <summary>
    /// Extracts the simple CLR name of an EF Core entity type without namespace or generic arity suffix.
    /// </summary>
    public static string GetSimpleEntityClrName(IEntityType entityType)
    {
        var name = entityType.ClrType.Name;
        var tickIndex = name.IndexOf('`');
        return tickIndex >= 0 ? name[..tickIndex] : name;
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="entityType"/> is an EF Core owned entity
    /// (<c>OwnsMany</c> or <c>OwnsOne().ToTable(...)</c>) mapped to its own distinct physical relational
    /// table rather than table-split onto its owner's table.
    /// </summary>
    public static bool IsSeparateTableOwnedEntity(IEntityType entityType, IModel model)
    {
        ArgumentNullException.ThrowIfNull(entityType);
        ArgumentNullException.ThrowIfNull(model);

        if (!entityType.IsOwned() || entityType.BaseType is not null)
        {
            return false;
        }

        var tableName = entityType.GetTableName();
        if (string.IsNullOrWhiteSpace(tableName))
        {
            return false;
        }

        var ownership = entityType.FindOwnership();
        if (ownership is null)
        {
            return false;
        }

        var schema = entityType.GetSchema() ?? model.GetDefaultSchema() ?? "public";
        var owner = ownership.PrincipalEntityType;
        var ownerTableName = owner.GetTableName();
        var ownerSchema = owner.GetSchema() ?? model.GetDefaultSchema() ?? "public";

        return string.IsNullOrWhiteSpace(ownerTableName)
            || !string.Equals(schema, ownerSchema, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(tableName, ownerTableName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="entityType"/> maps to a distinct physical
    /// relational table requiring Row-Level Security classification: either a non-owned root entity or
    /// a separate-table owned entity (<see cref="IsSeparateTableOwnedEntity"/>).
    /// </summary>
    public static bool IsMappedPhysicalTableEntity(IEntityType entityType, IModel model)
    {
        ArgumentNullException.ThrowIfNull(entityType);
        ArgumentNullException.ThrowIfNull(model);

        if (entityType.BaseType is not null || string.IsNullOrWhiteSpace(entityType.GetTableName()))
        {
            return false;
        }

        return !entityType.IsOwned() || IsSeparateTableOwnedEntity(entityType, model);
    }

    private RlsEntityPolicySpec BuildOwnershipInheritedSpec(
        IEntityType entityType,
        string? moduleName
    )
    {
        var clrName = GetSimpleEntityClrName(entityType);
        var effectiveModule = string.IsNullOrWhiteSpace(moduleName) ? "Unknown" : moduleName;
        var model = entityType.Model;

        var hops = new List<RlsParentHopSpec>();
        var visited = new HashSet<IEntityType> { entityType };
        var current = entityType;

        while (true)
        {
            var ownership = current.FindOwnership()
                ?? throw new InvalidOperationException(
                    $"Separate-table owned entity '{GetSimpleEntityClrName(current)}' in module '{effectiveModule}' "
                        + "has no EF Core ownership foreign key and cannot be auto-classified for RLS."
                );

            if (ownership.Properties.Count != 1 || ownership.PrincipalKey.Properties.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Separate-table owned entity '{clrName}' in module '{effectiveModule}' uses a composite ownership key "
                        + "and must be registered explicitly in RlsPolicyRegistry."
                );
            }

            var fkClrName = ownership.Properties[0].Name;
            var immediatePrincipal = ownership.PrincipalEntityType;
            var physicalPrincipal = immediatePrincipal;
            var skippedTableSplitOwner = false;

            while (
                physicalPrincipal.IsOwned() && !IsSeparateTableOwnedEntity(physicalPrincipal, model)
            )
            {
                skippedTableSplitOwner = true;
                physicalPrincipal = physicalPrincipal.FindOwnership()?.PrincipalEntityType
                    ?? throw new InvalidOperationException(
                        $"Table-split intermediate owner '{GetSimpleEntityClrName(physicalPrincipal)}' for '{clrName}' "
                            + $"in module '{effectiveModule}' has no principal owner."
                    );
            }

            string parentKeyClrName;
            if (skippedTableSplitOwner)
            {
                var physicalPk = physicalPrincipal.FindPrimaryKey();
                if (physicalPk is null || physicalPk.Properties.Count != 1)
                {
                    throw new InvalidOperationException(
                        $"Physical owner '{GetSimpleEntityClrName(physicalPrincipal)}' of '{clrName}' in module '{effectiveModule}' "
                            + "does not have a single-column primary key and must be registered explicitly in RlsPolicyRegistry."
                    );
                }

                parentKeyClrName = physicalPk.Properties[0].Name;
            }
            else
            {
                parentKeyClrName = ownership.PrincipalKey.Properties[0].Name;
            }

            var principalClrName = GetSimpleEntityClrName(physicalPrincipal);
            hops.Add(new RlsParentHopSpec(principalClrName, fkClrName, parentKeyClrName));

            if (!visited.Add(physicalPrincipal))
            {
                throw new InvalidOperationException(
                    $"Cyclic EF Core ownership chain detected while resolving RLS policy for '{clrName}' in module '{effectiveModule}'."
                );
            }

            var principalIsExplicit = TryGetSpec(principalClrName, moduleName, out var ownerSpec);
            if (!principalIsExplicit && IsSeparateTableOwnedEntity(physicalPrincipal, model))
            {
                current = physicalPrincipal;
                continue;
            }

            ownerSpec ??= GetSpec(physicalPrincipal, moduleName);

            switch (ownerSpec.Tier)
            {
                case RlsTableTier.ChildParentScoped:
                {
                    if (
                        string.IsNullOrWhiteSpace(ownerSpec.ParentTableEntityClrName)
                        || string.IsNullOrWhiteSpace(ownerSpec.ForeignKeyClrName)
                    )
                    {
                        throw new InvalidOperationException(
                            $"Owner entity '{ownerSpec.EntityClrName}' of owned entity '{clrName}' in module '{effectiveModule}' "
                                + "is ChildParentScoped without a valid parent hop."
                        );
                    }

                    hops.Add(
                        new RlsParentHopSpec(
                            ownerSpec.ParentTableEntityClrName,
                            ownerSpec.ForeignKeyClrName,
                            ownerSpec.ParentKeyClrName ?? "Id"
                        )
                    );
                    if (ownerSpec.AdditionalParentHops is { Count: > 0 })
                    {
                        hops.AddRange(ownerSpec.AdditionalParentHops);
                    }

                    return new RlsEntityPolicySpec(
                        EntityClrName: clrName,
                        ModuleName: effectiveModule,
                        Tier: RlsTableTier.ChildParentScoped,
                        TenantIdColumnClrName: null,
                        ParentTableEntityClrName: hops[0].ParentEntityClrName,
                        ForeignKeyClrName: hops[0].ForeignKeyClrName,
                        ParentKeyClrName: hops[0].ParentKeyClrName,
                        AdditionalParentHops: hops.Count > 1 ? hops.Skip(1).ToList() : null,
                        AllowPlatformScope: ownerSpec.AllowPlatformScope,
                        Notes: $"Auto-derived from EF Core ownership chain rooted at '{ownerSpec.EntityClrName}'.",
                        InheritParentGlobalRead: ownerSpec.InheritParentGlobalRead
                    );
                }

                case RlsTableTier.StrictTenant:
                case RlsTableTier.HybridStrict:
                case RlsTableTier.HybridGlobalInheritedRead:
                case RlsTableTier.PlatformInfraTenantScoped:
                case RlsTableTier.CrossTenantIdentity:
                {
                    return new RlsEntityPolicySpec(
                        EntityClrName: clrName,
                        ModuleName: effectiveModule,
                        Tier: RlsTableTier.ChildParentScoped,
                        TenantIdColumnClrName: null,
                        ParentTableEntityClrName: hops[0].ParentEntityClrName,
                        ForeignKeyClrName: hops[0].ForeignKeyClrName,
                        ParentKeyClrName: hops[0].ParentKeyClrName,
                        AdditionalParentHops: hops.Count > 1 ? hops.Skip(1).ToList() : null,
                        AllowPlatformScope: ownerSpec.AllowPlatformScope,
                        Notes: $"Auto-derived from EF Core ownership chain rooted at '{ownerSpec.EntityClrName}'.",
                        InheritParentGlobalRead: ownerSpec.Tier
                            == RlsTableTier.HybridGlobalInheritedRead
                    );
                }

                case RlsTableTier.PlatformOnly:
                case RlsTableTier.PlatformGlobalWriteFenced:
                case RlsTableTier.OutboxWriteAppend:
                {
                    return new RlsEntityPolicySpec(
                        EntityClrName: clrName,
                        ModuleName: effectiveModule,
                        Tier: ownerSpec.Tier,
                        TenantIdColumnClrName: null,
                        Notes: $"Auto-derived {ownerSpec.Tier} tier from EF Core owner '{ownerSpec.EntityClrName}'."
                    );
                }

                default:
                    throw new InvalidOperationException(
                        $"Cannot auto-derive RLS policy for separate-table owned entity '{clrName}' in module '{effectiveModule}' "
                            + $"from owner '{ownerSpec.EntityClrName}' with tier '{ownerSpec.Tier}'. Register an explicit spec in RlsPolicyRegistry."
                    );
            }
        }
    }

    private static IReadOnlyList<RlsEntityPolicySpec> BuildAllSpecs()
    {
        var specs = new List<RlsEntityPolicySpec>(380);

        // Local helpers for concise, readable, audit-friendly manifest entries.
        void Strict(string module, params string[] entities)
        {
            foreach (var e in entities)
            {
                specs.Add(
                    new RlsEntityPolicySpec(e, module, RlsTableTier.StrictTenant, "TenantId")
                );
            }
        }

        void Hybrid(string module, params string[] entities)
        {
            foreach (var e in entities)
            {
                specs.Add(
                    new RlsEntityPolicySpec(e, module, RlsTableTier.HybridStrict, "TenantId")
                );
            }
        }

        void HybridSovereign(string module, params string[] entities)
        {
            foreach (var e in entities)
            {
                specs.Add(
                    new RlsEntityPolicySpec(
                        e,
                        module,
                        RlsTableTier.HybridStrict,
                        TenantIdColumnClrName: "TenantId",
                        AllowSovereignHomeTenant: true
                    )
                );
            }
        }

        void InheritedRead(string module, string entity, string? globalFlagClrName = null)
        {
            specs.Add(
                new RlsEntityPolicySpec(
                    entity,
                    module,
                    RlsTableTier.HybridGlobalInheritedRead,
                    TenantIdColumnClrName: "TenantId",
                    GlobalFlagClrName: globalFlagClrName
                )
            );
        }

        void Child(
            string module,
            string entity,
            string parentEntity,
            string fkClrName,
            string parentKeyClrName = "Id",
            IReadOnlyList<RlsParentHopSpec>? additionalHops = null,
            RlsParentHopSpec? secondaryParent = null,
            bool allowPlatformScope = false,
            bool inheritParentGlobalRead = true,
            string? publicReadFlagClrName = null,
            int? publicReadIntValue = null,
            string? notes = null
        )
        {
            specs.Add(
                new RlsEntityPolicySpec(
                    entity,
                    module,
                    RlsTableTier.ChildParentScoped,
                    TenantIdColumnClrName: null,
                    ParentTableEntityClrName: parentEntity,
                    ForeignKeyClrName: fkClrName,
                    ParentKeyClrName: parentKeyClrName,
                    AdditionalParentHops: additionalHops,
                    SecondaryParent: secondaryParent,
                    AllowPlatformScope: allowPlatformScope,
                    Notes: notes,
                    InheritParentGlobalRead: inheritParentGlobalRead,
                    PublicReadFlagClrName: publicReadFlagClrName,
                    PublicReadIntValue: publicReadIntValue
                )
            );
        }

        void PlatformOnly(string module, params string[] entities)
        {
            foreach (var e in entities)
            {
                specs.Add(
                    new RlsEntityPolicySpec(
                        e,
                        module,
                        RlsTableTier.PlatformOnly,
                        TenantIdColumnClrName: null
                    )
                );
            }
        }

        void PlatformGlobalWriteFenced(string module, params string[] entities)
        {
            foreach (var e in entities)
            {
                specs.Add(
                    new RlsEntityPolicySpec(
                        e,
                        module,
                        RlsTableTier.PlatformGlobalWriteFenced,
                        TenantIdColumnClrName: null
                    )
                );
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 1. SHARED PER-DBCONTEXT INFRASTRUCTURE ENTITIES (22 DbContexts × 3 = 66)
        // ═══════════════════════════════════════════════════════════════════════
        foreach (var module in AllModuleNames)
        {
            specs.Add(
                new RlsEntityPolicySpec(
                    "OutboxMessage",
                    module,
                    RlsTableTier.OutboxWriteAppend,
                    TenantIdColumnClrName: null,
                    Notes: "Transactional outbox message table: tenant INSERT append allowed, SELECT/UPDATE/DELETE strictly platform/bypass."
                )
            );
            specs.Add(
                new RlsEntityPolicySpec(
                    "InboxMessage",
                    module,
                    RlsTableTier.PlatformOnly,
                    TenantIdColumnClrName: null,
                    Notes: "Idempotent consumer inbox table: strictly platform/bypass for all operations."
                )
            );
            specs.Add(
                new RlsEntityPolicySpec(
                    "ModuleIdempotencyReceipt",
                    module,
                    RlsTableTier.PlatformInfraTenantScoped,
                    TenantIdColumnClrName: "TenantId",
                    PlatformEmptyGuidScoped: true,
                    Notes: "Durable idempotency receipts (Guid.Empty = platform scope)."
                )
            );
        }

        // ═══════════════════════════════════════════════════════════════════════
        // 2. CORE (1 domain/infra entity + 3 shared above = 4)
        // ═══════════════════════════════════════════════════════════════════════
        specs.Add(
            new RlsEntityPolicySpec(
                "CoreSequenceCounter",
                "Core",
                RlsTableTier.PlatformInfraTenantScoped,
                TenantIdColumnClrName: "TenantId",
                PlatformEmptyGuidScoped: true,
                Notes: "Durable multi-DB sequence counters (Guid.Empty = platform scope)."
            )
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 3. ACADEMY (17 domain entities + 3 shared = 20)
        // ═══════════════════════════════════════════════════════════════════════
        Strict(
            "Academy",
            "AthleteNumberSequence",
            "AttendanceCorrection",
            "SessionAttendance",
            "TrainingSession",
            "TrainingSessionCoach",
            "TrainingSessionSchedulingFence"
        );
        Hybrid(
            "Academy",
            "AcademyAthlete",
            "AcademyEnrollment",
            "AcademyProgram",
            "AcademySeason",
            "AcademyTenantSport",
            "AcademyTrial",
            "ExternalLocation",
            "GroupMembership",
            "ProgramOffering",
            "TrainingGroup",
            "TrainingGroupCoach"
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 4. ANALYTICS (2 domain entities + 3 shared = 5)
        // ═══════════════════════════════════════════════════════════════════════
        Hybrid("Analytics", "AnalyticsDailyMetric", "AnalyticsEvent");

        // ═══════════════════════════════════════════════════════════════════════
        // 5. CATALOGPRICING (15 domain entities + 3 shared = 18)
        // ═══════════════════════════════════════════════════════════════════════
        Hybrid(
            "CatalogPricing",
            "CatalogItem",
            "CustomerAgreementRate",
            "DiscountRule",
            "Offering",
            "PriceBook",
            "PriceBookVersion",
            "PriceEntry",
            "PriceQuote",
            "PriceQuoteLine",
            "PriceQuoteOverride",
            "PriceSnapshot",
            "PriceSnapshotLine",
            "PricingRule",
            "ResourceRentalOffering",
            "TaxCategory"
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 6. COMMUNICATION (6 domain entities + 3 shared = 9)
        // ═══════════════════════════════════════════════════════════════════════
        Strict("Communication", "ChannelConfiguration", "SentSmsLog");
        Hybrid("Communication", "SentEmailLog");
        InheritedRead("Communication", "MessageTemplate");
        Child("Communication", "DeliveryAttempt", "SentEmailLog", "SentEmailLogId");
        Child("Communication", "MessageTemplateVersion", "MessageTemplate", "TemplateId");

        // ═══════════════════════════════════════════════════════════════════════
        // 7. COMPLIANCE (11 domain entities + 3 shared = 14)
        // ═══════════════════════════════════════════════════════════════════════
        Strict("Compliance", "ConsentRecord", "ConsentSnapshot");
        Hybrid(
            "Compliance",
            "ComplianceReport",
            "DataSubjectRequest",
            "DsrModuleExecution",
            "DsrStatusHistory"
        );
        InheritedRead("Compliance", "RetentionPolicy");
        InheritedRead("Compliance", "DataInventoryItem");
        Child(
            "Compliance",
            "RetentionExecution",
            "RetentionPolicy",
            "RetentionPolicyId",
            allowPlatformScope: true,
            inheritParentGlobalRead: false,
            notes: "Operational retention job logs are strictly tenant-isolated (never inherit global policy reads); platform scope retains full audit visibility."
        );
        PlatformGlobalWriteFenced("Compliance", "RegulationProfile", "ConsentPurpose");

        // ═══════════════════════════════════════════════════════════════════════
        // 8. CRM (17 domain entities + 3 shared = 20)
        // ═══════════════════════════════════════════════════════════════════════
        Strict(
            "CRM",
            "CrmAccountPartyRef",
            "CrmContactPartyRef",
            "CrmDealContactRole",
            "CrmIdempotencyReceipt",
            "CrmLead",
            "CrmLegacyOrigin",
            "CrmOpportunity",
            "CrmOpportunityStageHistory",
            "CrmPartyOperationCorrelation",
            "CrmPipeline",
            "CrmPipelineRule",
            "CrmPipelineStage",
            "CrmPipelineTransition",
            "CrmRecordManagerGrant",
            "CrmSalesActivity",
            "CrmTenantSettings",
            "CrmUserPreferenceSettings"
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 9. CUSTOMFIELDS (17 domain entities + 3 shared = 20)
        // ═══════════════════════════════════════════════════════════════════════
        Hybrid(
            "CustomFields",
            "CustomFieldEncryptionAuditLog",
            "CustomFieldMigrationSession",
            "CustomFieldTenantEncryptionKey",
            "CustomFieldValue",
            "EntityFieldValue",
            "EntityFieldValueOption",
            "FieldValueSnapshot"
        );
        InheritedRead("CustomFields", "CustomField", globalFlagClrName: "IsGloballyAvailable");
        InheritedRead("CustomFields", "OptionSet");
        InheritedRead("CustomFields", "OptionSetVersion");
        InheritedRead("CustomFields", "OptionSetItem");
        InheritedRead("CustomFields", "FieldGroup");
        InheritedRead("CustomFields", "FieldDefinition");
        InheritedRead("CustomFields", "FieldVersion");
        InheritedRead("CustomFields", "FieldOption");
        InheritedRead("CustomFields", "FieldVisibilityRule");
        PlatformGlobalWriteFenced("CustomFields", "ExtensibleEntityType");

        // ═══════════════════════════════════════════════════════════════════════
        // 10. DATATRANSFER (3 domain entities + 3 shared = 6)
        // ═══════════════════════════════════════════════════════════════════════
        Hybrid("DataTransfer", "DataTransferJob", "ExternalLegacyKeyMap", "SavedMappingPreset");

        // ═══════════════════════════════════════════════════════════════════════
        // 11. ENTITLEMENTS (50 domain entities + 3 shared = 53)
        // ═══════════════════════════════════════════════════════════════════════
        Strict(
            "Entitlements",
            "AnalyticsSnapshot",
            "CommissionChargeAttempt",
            "CommissionInvoice",
            "CommissionLedgerEntry",
            "DunningNotification",
            "Invoice",
            "InvoiceLineItem",
            "PaymentTransaction",
            "PlatformCommission",
            "PromotionRedemption",
            "QuotaCounter",
            "RecurringBillingAttempt",
            "TenantFeatureDefinition",
            "TenantFeatureOverride",
            "TenantPaymentGateway",
            "TenantPlan",
            "TenantPlanPromotion",
            "TenantStripeAccount",
            "TenantSubscription",
            "TrialNotification",
            "TrialSnapshot",
            "UserSubscription"
        );
        Hybrid("Entitlements", "QuotaReservationLease");
        Child("Entitlements", "OverrideCostAdjustment", "TenantFeatureOverride", "OverrideId");
        Child("Entitlements", "TenantPlanFeature", "TenantPlan", "TenantPlanId");
        Child("Entitlements", "TenantPlanPrice", "TenantPlan", "TenantPlanId");
        Child("Entitlements", "TenantPlanVersion", "TenantPlan", "TenantPlanId");
        PlatformOnly(
            "Entitlements",
            "PendingSignupSession",
            "SignupSessionAnswer",
            "OperationalAlert",
            "AnalyticsReportPreference",
            "StripeEventLog",
            "PaymobEventLog"
        );
        PlatformGlobalWriteFenced(
            "Entitlements",
            "ConnectPlatformSettings",
            "Edition",
            "EditionCategory",
            "EditionFeature",
            "EditionPrice",
            "EditionPromotion",
            "EditionVersion",
            "Feature",
            "GatewayPriceMapping",
            "OnboardingAnswerOption",
            "OnboardingAnswerOptionCondition",
            "OnboardingQuestion",
            "RecommendationRule",
            "SignupContentSettings",
            "SignupCustomerLogo",
            "SignupTrustMark",
            "SignupWelcomeContent"
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 12. FINANCE (7 domain entities + 3 shared = 10)
        // ═══════════════════════════════════════════════════════════════════════
        Hybrid(
            "Finance",
            "CustomerInvoice",
            "CustomerInvoiceAdjustment",
            "CustomerInvoiceLine",
            "PaymentAllocation",
            "PaymentReceipt",
            "PaymentRefund",
            "RecordedPayment"
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 13. HRMS (35 domain entities + 3 shared = 38)
        // ═══════════════════════════════════════════════════════════════════════
        Hybrid(
            "Hrms",
            "AttendanceRecord",
            "AttendanceRecordCorrection",
            "Candidate",
            "CandidateActivity",
            "CandidateDocument",
            "CandidateInterview",
            "Certification",
            "CompensationComponent",
            "CompensationRecord",
            "EmploymentContract",
            "EmploymentLifecycleChange",
            "EmploymentRecord",
            "JobDefinition",
            "JobGrade",
            "LeaveBalance",
            "LeaveBalanceMovement",
            "LeaveRequest",
            "LeaveType",
            "PayrollEmployeeResult",
            "PayrollLineItem",
            "PayrollPeriod",
            "PayrollRun",
            "PublicHoliday",
            "Qualification",
            "ShiftTemplate",
            "StaffAssignment",
            "StaffAvailability",
            "StaffCompetency",
            "StaffDocument",
            "StaffMember",
            "StaffPersonalRecord",
            "StaffScheduleAssignment",
            "StaffShiftAssignment",
            "WorkSchedule",
            "WorkScheduleDay"
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 14. IDENTITY (55 domain entities + 3 shared = 58)
        // ═══════════════════════════════════════════════════════════════════════
        Strict(
            "Identity",
            "LoginThemePurchase",
            "OperationalScopeGrant",
            "TenantDomain",
            "TenantPermission",
            "TenantSettings",
            "TenantThemeFavorite",
            "ThemeApplyLog",
            "User"
        );
        HybridSovereign(
            "Identity",
            "Admin",
            "AdminDelegation",
            "AdminPreference",
            "AdminRole",
            "AdminSecurityProfile",
            "AdminWorkspacePin",
            "PersonalAccessToken",
            "DeviceRegistration",
            "RefreshToken",
            "OtpCode",
            "AdminPasskey",
            "ScopeGrant"
        );
        Hybrid(
            "Identity",
            "AuditLog",
            "IdentityProvider",
            "NotificationDispatchRecord",
            "OAuthApplication",
            "UserNotification",
            "QrLoginSession",
            "SettingsAuditLog",
            "SignupSession",
            "TenantMenuOverride"
        );
        InheritedRead("Identity", "Role");
        InheritedRead("Identity", "UserGroup");
        InheritedRead("Identity", "DashboardPreset");

        // Cross-tenant identity entities (deliberately use ScopedTenantId / MemberTenantId)
        specs.Add(
            new RlsEntityPolicySpec(
                "PasswordResetToken",
                "Identity",
                RlsTableTier.CrossTenantIdentity,
                TenantIdColumnClrName: "ScopedTenantId",
                AllowSovereignHomeTenant: true,
                Notes: "Cross-tenant password recovery token scoped via ScopedTenantId or PreAuthLookup elevation."
            )
        );
        specs.Add(
            new RlsEntityPolicySpec(
                "TenantMembership",
                "Identity",
                RlsTableTier.CrossTenantIdentity,
                TenantIdColumnClrName: "MemberTenantId",
                AllowSovereignHomeTenant: true,
                Notes: "Cross-tenant standing membership grant scoped via MemberTenantId."
            )
        );

        // Remaining pure-join / child Identity entities (parent-FK EXISTS RLS)
        Child("Identity", "AdminUserGroup", "Admin", "AdminId");
        Child("Identity", "AdminWorkspaceEntryPreference", "Admin", "AdminId");
        Child(
            "Identity",
            "ExternalLogin",
            "Admin",
            "AdminId",
            secondaryParent: new RlsParentHopSpec("User", "UserId")
        );
        Child(
            "Identity",
            "NotificationPreference",
            "Admin",
            "UserId",
            secondaryParent: new RlsParentHopSpec("User", "UserId")
        );
        Child(
            "Identity",
            "PasswordHistory",
            "Admin",
            "PrincipalId",
            secondaryParent: new RlsParentHopSpec("User", "PrincipalId")
        );
        Child("Identity", "RoleMenuItem", "Role", "RoleId");
        Child("Identity", "RolePermission", "Role", "RoleId");
        Child("Identity", "RoleWorkspaceEntryPolicy", "Role", "RoleId");
        Child("Identity", "UserGroupRestriction", "UserGroup", "UserGroupId");
        Child("Identity", "UserGroupRole", "UserGroup", "UserGroupId");
        Child(
            "Identity",
            "WebAuthnChallenge",
            "Admin",
            "AdminId",
            allowPlatformScope: false,
            notes: "AdminId is nullable for discoverable passkeys; NULL AdminId rows are strictly denied unless PreAuthLookup/bypass is active."
        );

        PlatformOnly(
            "Identity",
            "OpenIddictEntityFrameworkCoreApplication",
            "OpenIddictEntityFrameworkCoreAuthorization",
            "OpenIddictEntityFrameworkCoreToken"
        );
        PlatformGlobalWriteFenced(
            "Identity",
            "Tenant",
            "LoginTheme",
            "MenuItem",
            "Permission",
            "SystemSettings",
            "Workspace",
            "OpenIddictEntityFrameworkCoreScope"
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 15. INTEGRATIONS (7 domain entities + 3 shared = 10)
        // ═══════════════════════════════════════════════════════════════════════
        Strict(
            "Integrations",
            "ApiKey",
            "ApiKeyUsageLog",
            "ApiKeyDailyStats",
            "ApiKeyScopeChangeLog"
        );
        Hybrid("Integrations", "WebhookSubscription", "WebhookDeliveryLog");
        specs.Add(
            new RlsEntityPolicySpec(
                "Integration",
                "Integrations",
                RlsTableTier.PlatformGlobalWriteFenced,
                TenantIdColumnClrName: null,
                Notes: "Skeleton catalog entity without TenantId: globally readable, writes fenced to platform scope."
            )
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 16. MARKETPLACE (14 domain entities + 3 shared = 17)
        // ═══════════════════════════════════════════════════════════════════════
        Strict("Marketplace", "AppPurchase", "AppReview", "DeveloperProfile");
        Child("Marketplace", "DeveloperPayout", "DeveloperProfile", "DeveloperProfileId");
        Child(
            "Marketplace",
            "AppListing",
            "DeveloperProfile",
            "DeveloperProfileId",
            allowPlatformScope: true,
            publicReadFlagClrName: "IsPublished",
            notes: "Published listings are storefront-readable; drafts and all writes are fenced to owning DeveloperProfile tenant or platform scope."
        );
        Child(
            "Marketplace",
            "AppPricing",
            "AppListing",
            "AppListingId",
            additionalHops: [new RlsParentHopSpec("DeveloperProfile", "DeveloperProfileId")],
            allowPlatformScope: true,
            inheritParentGlobalRead: true,
            notes: "Readable when parent AppListing is published or owned by caller developer; writes fenced to owning developer or platform."
        );
        Child(
            "Marketplace",
            "AppScreenshot",
            "AppListing",
            "AppListingId",
            additionalHops: [new RlsParentHopSpec("DeveloperProfile", "DeveloperProfileId")],
            allowPlatformScope: true,
            inheritParentGlobalRead: true,
            notes: "Readable when parent AppListing is published or owned by caller developer; writes fenced to owning developer or platform."
        );
        Child(
            "Marketplace",
            "AppInstallCount",
            "AppListing",
            "AppListingId",
            additionalHops: [new RlsParentHopSpec("DeveloperProfile", "DeveloperProfileId")],
            allowPlatformScope: true,
            inheritParentGlobalRead: true,
            notes: "Readable when parent AppListing is published or owned by caller developer; writes fenced to owning developer or platform."
        );
        Child(
            "Marketplace",
            "AppCategoryMapping",
            "AppListing",
            "AppListingId",
            additionalHops: [new RlsParentHopSpec("DeveloperProfile", "DeveloperProfileId")],
            allowPlatformScope: true,
            inheritParentGlobalRead: true,
            notes: "Readable when parent AppListing is published or owned by caller developer; writes fenced to owning developer or platform."
        );
        Child(
            "Marketplace",
            "AppSubmission",
            "AppListing",
            "AppListingId",
            additionalHops: [new RlsParentHopSpec("DeveloperProfile", "DeveloperProfileId")],
            allowPlatformScope: true,
            inheritParentGlobalRead: false,
            notes: "Private developer submission workflow: strictly owning developer or platform scope."
        );
        Child(
            "Marketplace",
            "AppReviewTask",
            "AppSubmission",
            "AppSubmissionId",
            additionalHops:
            [
                new RlsParentHopSpec("AppListing", "AppListingId"),
                new RlsParentHopSpec("DeveloperProfile", "DeveloperProfileId"),
            ],
            allowPlatformScope: true,
            inheritParentGlobalRead: false,
            notes: "Private marketplace review tasks: strictly owning developer or platform moderation scope."
        );
        Child("Marketplace", "AppReviewReply", "AppReview", "AppReviewId");
        PlatformGlobalWriteFenced("Marketplace", "AppCategory", "MarketplaceCommissionSettings");

        // ═══════════════════════════════════════════════════════════════════════
        // 17. MEDIA (4 domain entities + 3 shared = 7)
        // ═══════════════════════════════════════════════════════════════════════
        Strict("Media", "MediaAccessGrant", "MediaFolder");
        Hybrid("Media", "Medias");
        InheritedRead("Media", "MediaFile");

        // ═══════════════════════════════════════════════════════════════════════
        // 18. ORGANIZATIONCORE (7 domain entities + 3 shared = 10)
        // ═══════════════════════════════════════════════════════════════════════
        Hybrid(
            "OrganizationCore",
            "Branch",
            "BusinessUnit",
            "Department",
            "LegalEntity",
            "Site",
            "Team",
            "BranchSearchTerm"
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 19. PARTYKERNEL (12 domain entities + 3 shared = 15)
        // ═══════════════════════════════════════════════════════════════════════
        Strict(
            "PartyKernel",
            "ContactPointCreateReceipt",
            "PartyOrganizationCreateReceipt",
            "PartyPersonCreateReceipt",
            "PartyTenantUsage"
        );
        Hybrid(
            "PartyKernel",
            "ContactPoint",
            "MergeCandidate",
            "Party",
            "PartyOrganization",
            "PartyPerson",
            "PartyRelationship",
            "PartyRole",
            "PartyLookupSearchTerm"
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 20. PLUGINS (8 domain entities + 3 shared = 11)
        // ═══════════════════════════════════════════════════════════════════════
        Strict(
            "Plugins",
            "PluginApiKey",
            "PluginDataStore",
            "PluginExecutionLog",
            "PluginInstallation",
            "PluginPermissionGrant",
            "PluginWebhookSubscription"
        );
        specs.Add(
            new RlsEntityPolicySpec(
                "PluginDefinition",
                "Plugins",
                RlsTableTier.HybridGlobalInheritedRead,
                TenantIdColumnClrName: "DeveloperTenantId",
                AllowPlatformScope: true,
                Notes: "First-party (DeveloperTenantId IS NULL) and Published (Status=4) plugins are readable; drafts and writes are fenced to owning DeveloperTenantId or platform scope.",
                PublicReadFlagClrName: "Status",
                PublicReadIntValue: 4
            )
        );
        Child(
            "Plugins",
            "PluginVersion",
            "PluginDefinition",
            "PluginDefinitionId",
            allowPlatformScope: true,
            inheritParentGlobalRead: true,
            notes: "Versions of first-party or Published plugins are readable; draft versions and all writes are fenced to owning DeveloperTenantId or platform scope."
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 21. SPORTSCORE (5 domain entities + 3 shared = 8)
        // ═══════════════════════════════════════════════════════════════════════
        Hybrid("SportsCore", "AthleteProfile", "AthleteSportParticipation", "CoachSportProfile");
        PlatformGlobalWriteFenced("SportsCore", "Sport", "Discipline");

        // ═══════════════════════════════════════════════════════════════════════
        // 22. VENUE (18 domain entities + 3 shared = 21)
        // ═══════════════════════════════════════════════════════════════════════
        Hybrid(
            "Venue",
            "AvailabilityCalendar",
            "AvailabilityException",
            "AvailabilityWindow",
            "Blackout",
            "BookingHold",
            "BookingIdempotencyRecord",
            "BookingRequest",
            "BookingStatusHistory",
            "CapacityLedgerEntry",
            "Facility",
            "FacilityResourceProfile",
            "GuestReservationAccess",
            "MaintenanceBlock",
            "Reservation",
            "ResourceCapacityBucket",
            "SchedulableResource",
            "VenueProfile"
        );
        Child(
            "Venue",
            "FacilityResourceUsageType",
            "FacilityResourceProfile",
            "FacilityResourceProfileId",
            notes: "OwnsMany separate-table owned collection of FacilityResourceProfile."
        );

        // ═══════════════════════════════════════════════════════════════════════
        // 23. WORKMANAGEMENT (1 domain entity + 3 shared = 4)
        // ═══════════════════════════════════════════════════════════════════════
        Hybrid("WorkManagement", "WorkItem");

        return specs;
    }

    private sealed class ModuleEntityKeyComparer : IEqualityComparer<(string Module, string Entity)>
    {
        public static readonly ModuleEntityKeyComparer Instance = new();

        public bool Equals((string Module, string Entity) x, (string Module, string Entity) y) =>
            string.Equals(x.Module, y.Module, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Entity, y.Entity, StringComparison.Ordinal);

        public int GetHashCode((string Module, string Entity) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Module),
                StringComparer.Ordinal.GetHashCode(obj.Entity)
            );
    }
}
