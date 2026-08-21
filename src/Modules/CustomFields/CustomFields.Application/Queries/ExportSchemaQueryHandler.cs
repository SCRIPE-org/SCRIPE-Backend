using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Exports a portable custom-field schema — Wave 6 row 6.5.
///
/// <para>
/// Not <c>ICacheable</c>: an export is a point-in-time snapshot someone is about to diff or re-import.
/// </para>
/// </summary>
/// <param name="EntityTypeKey">One entity type, or null for every one the caller can see.</param>
public sealed record ExportSchemaQuery(string? EntityTypeKey = null)
    : IQuery<Result<SchemaBundle>>;

/// <summary>
/// Handler for <see cref="ExportSchemaQuery"/>.
///
/// READS BOTH TABLES, BECAUSE NEITHER IS COMPLETE
/// ----------------------------------------------
/// <c>ValidatorKind</c>/<c>ValidatorParam</c> live only on <c>CustomField</c>; <c>FieldGroupId</c>
/// lives only on the <c>FieldDefinition</c> twin. Reading one table would silently drop half the
/// schema, and the loss would surface only on re-import — which is the worst possible time.
///
/// FIELD-LEVEL SECURITY APPLIES HERE TOO
/// -------------------------------------
/// Same reasoning as the definition export: a restricted field must not appear. A schema bundle is
/// arguably a MORE attractive read-around than a spreadsheet, because it is machine-readable and its
/// whole purpose is to be moved somewhere else.
///
/// A DEFINITION'S GROUP IS RESOLVED TO A KEY, AND A MISSING GROUP IS NOT AN ERROR
/// -----------------------------------------------------------------------------
/// A twin can point at a group that has since been soft-deleted — <c>OnDelete(SetNull)</c> only fires
/// on a hard delete, and the delete handler soft-deletes. So an unresolvable group id exports as
/// <c>null</c> (ungrouped) rather than failing the whole export. Ungrouped is always a legal state,
/// and refusing to export a schema because one group is in the recycle bin would be a worse trade.
/// </summary>
public sealed class ExportSchemaQueryHandler
    : IRequestHandler<ExportSchemaQuery, Result<SchemaBundle>>
{
    /// <summary>Same cap as the definition export, for the same reason.</summary>
    private const int MaxDefinitions = 10_000;

    private readonly ICustomFieldRepository _fields;
    private readonly IFieldDefinitionRepository _definitions;
    private readonly IFieldGroupRepository _groups;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICustomFieldRestrictionResolver _restrictions;
    private readonly ILocalizer _l;

    public ExportSchemaQueryHandler(
        ICustomFieldRepository fields,
        IFieldDefinitionRepository definitions,
        IFieldGroupRepository groups,
        IEntityTypeRegistry entityTypes,
        ICustomFieldRestrictionResolver restrictions,
        ILocalizer localizer)
    {
        _fields = fields;
        _definitions = definitions;
        _groups = groups;
        _entityTypes = entityTypes;
        _restrictions = restrictions;
        _l = localizer;
    }

    public async Task<Result<SchemaBundle>> Handle(ExportSchemaQuery request, CancellationToken ct)
    {
        var scopedKey = string.IsNullOrEmpty(request.EntityTypeKey) ? null : request.EntityTypeKey;

        if (scopedKey is not null && !_entityTypes.IsRegistered(scopedKey))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = scopedKey }]);
        }

        var (fields, _) = await _fields.GetPagedAsync(
            page: 1, pageSize: MaxDefinitions + 1, search: null, entityTypeKey: scopedKey, ct);

        if (fields.Count > MaxDefinitions)
        {
            return Error.Validation(
                ErrorCodes.Range, _l["customFields.export.tooManyRows", new { max = MaxDefinitions }]);
        }

        var visible = FilterRestricted(fields);

        // The twins, for FieldGroupId. Fetched by the ids we already hold rather than by a second
        // paged read, so the two sides cannot disagree about which definitions are in scope.
        // FieldDefinition.Id IS CustomField.Id (Wave 1's dual-write ruling), so no join is needed.
        //
        // The only available method ignores the tenant filter, and that is SAFE HERE for a specific
        // reason worth stating: every id passed in came from the tenant-FILTERED read above, so this
        // is a strict descent from an already-authorized set rather than a cross-tenant lookup. It
        // would stop being safe the moment a caller-supplied id reached it.
        var twins = visible.Count == 0
            ? []
            : await _definitions.GetByIdsIgnoringTenantAsync(visible.Select(f => f.Id).ToArray(), ct);
        var groupIdByDefinitionId = twins
            .Where(t => t.FieldGroupId.HasValue)
            .ToDictionary(t => t.Id, t => t.FieldGroupId!.Value);

        var groupsByEntityType = new Dictionary<string, IReadOnlyList<FieldGroup>>(StringComparer.Ordinal);
        foreach (var entityTypeKey in visible.Select(f => f.EntityTypeKey).Distinct(StringComparer.Ordinal))
        {
            groupsByEntityType[entityTypeKey] = await _groups.GetByEntityTypeAsync(entityTypeKey, ct);
        }

        var groupById = groupsByEntityType.Values
            .SelectMany(g => g)
            .GroupBy(g => g.Id)
            .ToDictionary(g => g.Key, g => g.First());

        var exportedDefinitions = visible
            .Select(field => new SchemaDefinition(
                EntityTypeKey: field.EntityTypeKey,
                Key: field.Key,
                LabelEn: field.LabelEn,
                LabelAr: field.LabelAr,
                PlaceholderEn: field.PlaceholderEn,
                PlaceholderAr: field.PlaceholderAr,
                ValueType: field.ValueType,
                IsRequired: field.IsRequired,
                IsActive: field.IsActive,
                SortOrder: field.SortOrder,
                Options: field.Options,
                OptionsAr: field.OptionsAr,
                ValidatorKind: field.ValidatorKind,
                ValidatorParam: field.ValidatorParam,
                Sensitivity: field.Sensitivity,
                IsExportable: field.IsExportable,
                // Resolved to a KEY. An id that no longer resolves -- a soft-deleted group, which the
                // SetNull FK never cleaned up because the delete was soft -- becomes null rather than
                // failing the export.
                GroupStableKey: groupIdByDefinitionId.TryGetValue(field.Id, out var groupId)
                    && groupById.TryGetValue(groupId, out var group)
                        ? group.StableKey
                        : null,
                IsGlobal: field.TenantId is null,
                ReferenceTargetEntityTypeKey: field.ReferenceTargetEntityTypeKey))
            .OrderBy(d => d.EntityTypeKey, StringComparer.Ordinal)
            .ThenBy(d => d.SortOrder)
            .ThenBy(d => d.Key, StringComparer.Ordinal)
            .ToList();

        // Every group in scope, not only the referenced ones. An empty group is part of the schema --
        // an admin arranged a form that way -- and dropping it would make a round trip lossy.
        var exportedGroups = groupsByEntityType.Values
            .SelectMany(g => g)
            .Select(g => new SchemaGroup(
                g.EntityTypeKey, g.StableKey, g.LabelEn, g.LabelAr, g.SortOrder, g.TenantId is null))
            .OrderBy(g => g.EntityTypeKey, StringComparer.Ordinal)
            .ThenBy(g => g.SortOrder)
            .ThenBy(g => g.StableKey, StringComparer.Ordinal)
            .ToList();

        return Result<SchemaBundle>.Success(new SchemaBundle(
            SchemaBundle.CurrentFormatVersion, scopedKey, exportedGroups, exportedDefinitions));
    }

    /// <summary>
    /// Drops definitions whose key the caller may not see. Same per-entity-type resolution and same
    /// deny-by-default on an unresolvable entity type as the definition export.
    /// </summary>
    private List<CustomField> FilterRestricted(IReadOnlyList<CustomField> fields)
    {
        var visible = new List<CustomField>(fields.Count);

        foreach (var group in fields.GroupBy(f => f.EntityTypeKey, StringComparer.Ordinal))
        {
            var entityType = _entityTypes.Get(group.Key);
            if (entityType is null || string.IsNullOrEmpty(entityType.PermissionResource))
            {
                continue;
            }

            var restricted = _restrictions.GetRestrictedKeys(entityType.PermissionResource);
            visible.AddRange(
                restricted.Count == 0 ? group : group.Where(f => !restricted.Contains(f.Key)));
        }

        return visible;
    }
}
