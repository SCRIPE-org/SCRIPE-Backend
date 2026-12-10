using Core.Infrastructure.RowLevelSecurity.Manifest;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Central declarative Row-Level Security manifest classifying all 380 EF Core mapped physical tables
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

    private static readonly Lazy<IReadOnlyList<RlsEntityPolicySpec>> LazyAllSpecs = new(() =>
        RlsPolicyManifestCatalog.BuildAll(AllModuleNames)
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
    /// Gets the complete declarative manifest of all 380 mapped physical table RLS specifications
    /// across all 22 DbContexts (including per-module shared infrastructure and separate-table owned entities).
    /// </summary>
    public IReadOnlyList<RlsEntityPolicySpec> AllSpecs => LazyAllSpecs.Value;

    /// <summary>
    /// Resolves the <see cref="RlsEntityPolicySpec"/> for the specified EF Core <see cref="IEntityType"/>.
    /// </summary>
    public RlsEntityPolicySpec GetSpec(IEntityType entityType) =>
        GetSpec(entityType, moduleName: null);

    /// <summary>
    /// Resolves the <see cref="RlsEntityPolicySpec"/> for the specified EF Core <see cref="IEntityType"/>
    /// scoped to an optional canonical module name.
    /// </summary>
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
            return RlsOwnedEntitySpecResolver.BuildOwnershipInheritedSpec(
                this,
                entityType,
                moduleName
            );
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
    public IReadOnlyList<ResolvedRlsTableSpec> ResolveAllFromModel(IModel model, string moduleName)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);

        return RlsModelMetadataResolver.ResolveAll(this, model, moduleName);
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
    public static bool IsSeparateTableOwnedEntity(IEntityType entityType, IModel model) =>
        RlsOwnedEntitySpecResolver.IsSeparateTableOwnedEntity(entityType, model);

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="entityType"/> maps to a distinct physical
    /// relational table requiring Row-Level Security classification: either a non-owned root entity or
    /// a separate-table owned entity (<see cref="IsSeparateTableOwnedEntity"/>).
    /// </summary>
    public static bool IsMappedPhysicalTableEntity(IEntityType entityType, IModel model) =>
        RlsOwnedEntitySpecResolver.IsMappedPhysicalTableEntity(entityType, model);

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
