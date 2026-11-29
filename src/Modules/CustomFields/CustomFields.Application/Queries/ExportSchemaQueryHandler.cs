using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.SchemaPortability;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Legacy v1 JSON schema-export query retained for API compatibility while portability is
/// quarantined. Authorized calls currently return a stable HTTP 409 conflict because this contract
/// cannot preserve platform-only versus global scope safely.
///
/// <para>
/// Not <c>ICacheable</c>; a future scope-safe v2 replacement must make its own caching decision.
/// </para>
/// </summary>
/// <param name="EntityTypeKey">One entity type, or null for every one the caller can see.</param>
/// <summary>
/// Represents the ExportSchemaQuery type.
/// </summary>
public sealed record ExportSchemaQuery(string? EntityTypeKey = null) : IQuery<Result<SchemaBundle>>;

/// <summary>
/// Fail-closed quarantine for <see cref="ExportSchemaQuery"/>. While
/// <see cref="SchemaPortabilityContainment.IsTemporarilyDisabled"/> is true, every request returns
/// the stable scope-safety conflict before key validation or any registry, repository, or restriction
/// lookup. The unreachable legacy projection remains temporarily in place only to support a
/// deliberate v2 replacement and must not be described or treated as an enabled export path.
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
        ILocalizer localizer
    )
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
        if (SchemaPortabilityContainment.IsTemporarilyDisabled)
        {
            return SchemaPortabilityContainment.CreateError(_l);
        }

        var scopedKey = string.IsNullOrEmpty(request.EntityTypeKey) ? null : request.EntityTypeKey;

        if (scopedKey is not null && !_entityTypes.IsRegistered(scopedKey))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = scopedKey }]
            );
        }

        var (fields, _) = await _fields.GetPagedAsync(
            page: 1,
            pageSize: MaxDefinitions + 1,
            search: null,
            entityTypeKey: scopedKey,
            ct
        );

        if (fields.Count > MaxDefinitions)
        {
            return Error.Validation(
                ErrorCodes.Range,
                _l["customFields.export.tooManyRows", new { max = MaxDefinitions }]
            );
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
        var twins =
            visible.Count == 0
                ? []
                : await _definitions.GetByIdsIgnoringTenantAsync(
                    visible.Select(f => f.Id).ToArray(),
                    ct
                );
        var groupIdByDefinitionId = twins
            .Where(t => t.FieldGroupId.HasValue)
            .ToDictionary(t => t.Id, t => t.FieldGroupId!.Value);

        var groupsByEntityType = new Dictionary<string, IReadOnlyList<FieldGroup>>(
            StringComparer.Ordinal
        );
        foreach (
            var entityTypeKey in visible
                .Select(f => f.EntityTypeKey)
                .Distinct(StringComparer.Ordinal)
        )
        {
            groupsByEntityType[entityTypeKey] = await _groups.GetByEntityTypeAsync(
                entityTypeKey,
                ct
            );
        }

        var groupById = groupsByEntityType
            .Values.SelectMany(g => g)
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
                ReferenceTargetEntityTypeKey: field.ReferenceTargetEntityTypeKey
            ))
            .OrderBy(d => d.EntityTypeKey, StringComparer.Ordinal)
            .ThenBy(d => d.SortOrder)
            .ThenBy(d => d.Key, StringComparer.Ordinal)
            .ToList();

        // Every group in scope, not only the referenced ones. An empty group is part of the schema --
        // an admin arranged a form that way -- and dropping it would make a round trip lossy.
        var exportedGroups = groupsByEntityType
            .Values.SelectMany(g => g)
            .Select(g => new SchemaGroup(
                g.EntityTypeKey,
                g.StableKey,
                g.LabelEn,
                g.LabelAr,
                g.SortOrder,
                g.TenantId is null
            ))
            .OrderBy(g => g.EntityTypeKey, StringComparer.Ordinal)
            .ThenBy(g => g.SortOrder)
            .ThenBy(g => g.StableKey, StringComparer.Ordinal)
            .ToList();

        return Result<SchemaBundle>.Success(
            new SchemaBundle(
                SchemaBundle.CurrentFormatVersion,
                scopedKey,
                exportedGroups,
                exportedDefinitions
            )
        );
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
                restricted.Count == 0 ? group : group.Where(f => !restricted.Contains(f.Key))
            );
        }

        return visible;
    }
}
