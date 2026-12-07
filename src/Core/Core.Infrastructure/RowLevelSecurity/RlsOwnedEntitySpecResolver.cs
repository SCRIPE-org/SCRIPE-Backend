using Core.Domain.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Discovers EF Core separate-table owned entities (<c>OwnsMany</c> and <c>OwnsOne().ToTable(...)</c>)
/// and derives inherited fail-closed <see cref="RlsEntityPolicySpec"/> chains from their EF Core
/// ownership metadata so future migrations cannot introduce unprotected physical tables.
/// </summary>
internal static class RlsOwnedEntitySpecResolver
{
    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="entityType"/> is an EF Core owned entity
    /// mapped to its own distinct physical relational table rather than table-split onto its owner's table.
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
    /// relational table requiring Row-Level Security classification.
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

    /// <summary>
    /// Automatically derives an <see cref="RlsEntityPolicySpec"/> for an unregistered separate-table
    /// owned entity by walking its EF Core ownership chain to the nearest classified owner.
    /// </summary>
    public static RlsEntityPolicySpec BuildOwnershipInheritedSpec(
        RlsPolicyRegistry registry,
        IEntityType entityType,
        string? moduleName
    )
    {
        var clrName = RlsPolicyRegistry.GetSimpleEntityClrName(entityType);
        var effectiveModule = string.IsNullOrWhiteSpace(moduleName) ? "Unknown" : moduleName;
        var model = entityType.Model;

        var hops = new List<RlsParentHopSpec>();
        var visited = new HashSet<IEntityType> { entityType };
        var current = entityType;

        while (true)
        {
            var ownership = current.FindOwnership()
                ?? throw new InvalidOperationException(
                    $"Separate-table owned entity '{RlsPolicyRegistry.GetSimpleEntityClrName(current)}' in module '{effectiveModule}' "
                        + "has no EF Core ownership foreign key and cannot be auto-classified for RLS."
                );

            if (ownership.Properties.Count != 1 || ownership.PrincipalKey.Properties.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Separate-table owned entity '{clrName}' in module '{effectiveModule}' uses a composite ownership key "
                        + "and must be registered explicitly in RlsPolicyRegistry."
                );
            }

            var (physicalPrincipal, parentKeyClrName) = ResolvePhysicalPrincipal(
                ownership,
                model,
                clrName,
                effectiveModule
            );

            var principalClrName = RlsPolicyRegistry.GetSimpleEntityClrName(physicalPrincipal);
            hops.Add(
                new RlsParentHopSpec(
                    principalClrName,
                    ownership.Properties[0].Name,
                    parentKeyClrName
                )
            );

            if (!visited.Add(physicalPrincipal))
            {
                throw new InvalidOperationException(
                    $"Cyclic EF Core ownership chain detected while resolving RLS policy for '{clrName}' in module '{effectiveModule}'."
                );
            }

            var principalIsExplicit = registry.TryGetSpec(
                principalClrName,
                moduleName,
                out var ownerSpec
            );
            if (!principalIsExplicit && IsSeparateTableOwnedEntity(physicalPrincipal, model))
            {
                current = physicalPrincipal;
                continue;
            }

            ownerSpec ??= registry.GetSpec(physicalPrincipal, moduleName);
            return DeriveSpecFromOwner(clrName, effectiveModule, hops, ownerSpec);
        }
    }

    private static (
        IEntityType PhysicalPrincipal,
        string ParentKeyClrName
    ) ResolvePhysicalPrincipal(
        IForeignKey ownership,
        IModel model,
        string rootOwnedClrName,
        string effectiveModule
    )
    {
        var physicalPrincipal = ownership.PrincipalEntityType;
        var skippedTableSplitOwner = false;

        while (physicalPrincipal.IsOwned() && !IsSeparateTableOwnedEntity(physicalPrincipal, model))
        {
            skippedTableSplitOwner = true;
            physicalPrincipal = physicalPrincipal.FindOwnership()?.PrincipalEntityType
                ?? throw new InvalidOperationException(
                    $"Table-split intermediate owner '{RlsPolicyRegistry.GetSimpleEntityClrName(physicalPrincipal)}' for '{rootOwnedClrName}' "
                        + $"in module '{effectiveModule}' has no principal owner."
                );
        }

        if (!skippedTableSplitOwner)
        {
            return (physicalPrincipal, ownership.PrincipalKey.Properties[0].Name);
        }

        var physicalPk = physicalPrincipal.FindPrimaryKey();
        if (physicalPk is null || physicalPk.Properties.Count != 1)
        {
            throw new InvalidOperationException(
                $"Physical owner '{RlsPolicyRegistry.GetSimpleEntityClrName(physicalPrincipal)}' of '{rootOwnedClrName}' in module '{effectiveModule}' "
                    + "does not have a single-column primary key and must be registered explicitly in RlsPolicyRegistry."
            );
        }

        return (physicalPrincipal, physicalPk.Properties[0].Name);
    }

    private static RlsEntityPolicySpec DeriveSpecFromOwner(
        string clrName,
        string effectiveModule,
        List<RlsParentHopSpec> hops,
        RlsEntityPolicySpec ownerSpec
    )
    {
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
