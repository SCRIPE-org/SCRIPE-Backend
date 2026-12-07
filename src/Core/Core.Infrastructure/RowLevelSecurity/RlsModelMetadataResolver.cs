using Core.Domain.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Resolves physical database schema, table, column, and parent-hop join metadata strictly from a
/// compiled provider EF Core <see cref="IModel"/> via <see cref="StoreObjectIdentifier.Table(string, string?)"/>.
/// </summary>
internal static class RlsModelMetadataResolver
{
    /// <summary>
    /// Resolves all distinct physical tables (root entities and separate-table owned entities) in
    /// <paramref name="model"/> into deterministically ordered <see cref="ResolvedRlsTableSpec"/> records.
    /// </summary>
    public static IReadOnlyList<ResolvedRlsTableSpec> ResolveAll(
        RlsPolicyRegistry registry,
        IModel model,
        string moduleName
    )
    {
        var allMapped = model
            .GetEntityTypes()
            .Where(et => RlsOwnedEntitySpecResolver.IsMappedPhysicalTableEntity(et, model))
            .GroupBy(et =>
                (et.GetSchema() ?? model.GetDefaultSchema() ?? "public", et.GetTableName()!)
            )
            .Select(g => g.OrderBy(et => et.IsOwned()).First())
            .ToList();

        var bySimpleName = allMapped
            .GroupBy(RlsPolicyRegistry.GetSimpleEntityClrName, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var resolved = new List<ResolvedRlsTableSpec>(allMapped.Count);
        foreach (var entityType in allMapped)
        {
            resolved.Add(ResolveEntity(registry, entityType, model, moduleName, bySimpleName));
        }

        return resolved
            .OrderBy(r => r.Schema, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.TableName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static ResolvedRlsTableSpec ResolveEntity(
        RlsPolicyRegistry registry,
        IEntityType entityType,
        IModel model,
        string moduleName,
        Dictionary<string, IEntityType> bySimpleName
    )
    {
        var spec = registry.GetSpec(entityType, moduleName);
        var tableName = entityType.GetTableName()!;
        var schema = entityType.GetSchema() ?? model.GetDefaultSchema() ?? "public";
        var storeObject = StoreObjectIdentifier.Table(tableName, schema);

        var (tenantColumnName, isTenantColumnNullable) = ResolveRequiredPropertyColumn(
            entityType,
            storeObject,
            spec.TenantIdColumnClrName,
            spec.EntityClrName,
            moduleName,
            nameof(spec.TenantIdColumnClrName)
        );
        var (globalFlagColumnName, _) = ResolveRequiredPropertyColumn(
            entityType,
            storeObject,
            spec.GlobalFlagClrName,
            spec.EntityClrName,
            moduleName,
            nameof(spec.GlobalFlagClrName)
        );

        string? publicReadColumnName = null;
        string? publicReadColumnStoreType = null;
        if (!string.IsNullOrWhiteSpace(spec.PublicReadFlagClrName))
        {
            var publicProp = entityType.FindProperty(spec.PublicReadFlagClrName)
                ?? throw new InvalidOperationException(
                    $"Entity '{spec.EntityClrName}' in module '{moduleName}' declares PublicReadFlagClrName='{spec.PublicReadFlagClrName}', "
                        + "but that property was not found in the compiled EF Core model."
                );
            publicReadColumnName = publicProp.GetColumnName(storeObject);
            publicReadColumnStoreType = publicProp.GetColumnType(storeObject);
        }

        var pkProp = entityType.FindPrimaryKey()?.Properties.FirstOrDefault()
            ?? entityType.GetProperties().FirstOrDefault();

        var (parentChain, secondaryParentHop) = ResolveParentChains(
            registry,
            entityType,
            storeObject,
            spec,
            bySimpleName,
            model,
            moduleName
        );
        var firstHop = parentChain.Count > 0 ? parentChain[0] : null;

        return new ResolvedRlsTableSpec(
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
            PrimaryKeyColumnName: pkProp?.GetColumnName(storeObject),
            PrimaryKeyColumnStoreType: pkProp?.GetColumnType(storeObject)
        );
    }

    private static (string? ColumnName, bool IsNullable) ResolveRequiredPropertyColumn(
        IEntityType entityType,
        StoreObjectIdentifier storeObject,
        string? propertyClrName,
        string entityClrName,
        string moduleName,
        string specFieldName
    )
    {
        if (string.IsNullOrWhiteSpace(propertyClrName))
        {
            return (null, false);
        }

        var prop = entityType.FindProperty(propertyClrName)
            ?? throw new InvalidOperationException(
                $"Entity '{entityClrName}' in module '{moduleName}' declares {specFieldName}='{propertyClrName}', "
                    + "but that property was not found in the compiled EF Core model."
            );

        return (prop.GetColumnName(storeObject), prop.IsNullable);
    }

    private static (
        IReadOnlyList<ResolvedRlsParentHop> ParentChain,
        ResolvedRlsParentHop? SecondaryParentHop
    ) ResolveParentChains(
        RlsPolicyRegistry registry,
        IEntityType entityType,
        StoreObjectIdentifier storeObject,
        RlsEntityPolicySpec spec,
        Dictionary<string, IEntityType> bySimpleName,
        IModel model,
        string moduleName
    )
    {
        if (spec.Tier != RlsTableTier.ChildParentScoped)
        {
            return ([], null);
        }

        if (
            string.IsNullOrWhiteSpace(spec.ParentTableEntityClrName)
            || string.IsNullOrWhiteSpace(spec.ForeignKeyClrName)
        )
        {
            throw new InvalidOperationException(
                $"ChildParentScoped entity '{spec.EntityClrName}' in module '{moduleName}' must define ParentTableEntityClrName and ForeignKeyClrName."
            );
        }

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

        var parentChain = new List<ResolvedRlsParentHop>(hops.Count);
        var currentChildEntity = entityType;
        var currentChildStoreObject = storeObject;

        foreach (var hop in hops)
        {
            var resolvedHop = ResolveParentHop(
                registry,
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

        var secondaryParentHop = spec.SecondaryParent is not null
            ? ResolveParentHop(
                registry,
                entityType,
                storeObject,
                spec.SecondaryParent,
                bySimpleName,
                model,
                moduleName
            )
            : null;

        return (parentChain, secondaryParentHop);
    }

    private static ResolvedRlsParentHop ResolveParentHop(
        RlsPolicyRegistry registry,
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
                $"Parent entity '{hop.ParentEntityClrName}' referenced by '{RlsPolicyRegistry.GetSimpleEntityClrName(childEntity)}' "
                    + $"was not found in module '{moduleName}' EF Core model."
            );
        }

        var fkProp = childEntity.FindProperty(hop.ForeignKeyClrName)
            ?? throw new InvalidOperationException(
                $"Foreign key property '{hop.ForeignKeyClrName}' was not found on '{RlsPolicyRegistry.GetSimpleEntityClrName(childEntity)}' in module '{moduleName}'."
            );
        var fkCol = fkProp.GetColumnName(childStoreObject)
            ?? throw new InvalidOperationException(
                $"Could not resolve physical FK column for '{RlsPolicyRegistry.GetSimpleEntityClrName(childEntity)}.{hop.ForeignKeyClrName}'."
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

        var parentSpec = registry.GetSpec(parentEntity, moduleName);
        var ptProp = !string.IsNullOrWhiteSpace(parentSpec.TenantIdColumnClrName)
            ? parentEntity.FindProperty(parentSpec.TenantIdColumnClrName)
            : null;
        var pgProp = !string.IsNullOrWhiteSpace(parentSpec.GlobalFlagClrName)
            ? parentEntity.FindProperty(parentSpec.GlobalFlagClrName)
            : null;
        var ppProp = !string.IsNullOrWhiteSpace(parentSpec.PublicReadFlagClrName)
            ? parentEntity.FindProperty(parentSpec.PublicReadFlagClrName)
            : null;

        return new ResolvedRlsParentHop(
            ParentEntityClrName: hop.ParentEntityClrName,
            ParentSchema: parentSchema,
            ParentTableName: parentTable,
            FkColumnName: fkCol,
            ParentKeyColumnName: parentKeyCol,
            ParentTenantColumnName: ptProp?.GetColumnName(parentStoreObject),
            ParentTenantColumnNullable: ptProp?.IsNullable ?? false,
            ParentTier: parentSpec.Tier,
            ParentAllowSovereignHomeTenant: parentSpec.AllowSovereignHomeTenant,
            ParentGlobalFlagColumnName: pgProp?.GetColumnName(parentStoreObject),
            FkColumnStoreType: fkProp.GetColumnType(childStoreObject),
            IsFkColumnNullable: fkProp.IsNullable,
            ParentPublicReadColumnName: ppProp?.GetColumnName(parentStoreObject),
            ParentPublicReadIntValue: parentSpec.PublicReadIntValue
        );
    }
}
