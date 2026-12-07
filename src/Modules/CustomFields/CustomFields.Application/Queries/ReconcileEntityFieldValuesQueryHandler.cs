using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for ReconcileEntityFieldValuesQuery -- Wave 1 Step 1.3 (design
/// spec §8, ruling D15), extended in Wave 1 Step 1.4 (rulings D22/D23) with
/// an optional per-entity-type scope and a full Text/Number/Boolean/Date
/// scalar-equality comparison. Read-only comparison of CustomFieldValue (old
/// shape) against EntityFieldValue (new shape).
/// </summary>
public sealed class ReconcileEntityFieldValuesQueryHandler
    : IRequestHandler<ReconcileEntityFieldValuesQuery, Result<ReconciliationReport>>
{
    private readonly ICustomFieldValueRepository _customFieldValues;
    private readonly IEntityFieldValueRepository _entityFieldValues;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IEntityFieldValueOptionRepository _entityFieldValueOptions;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    private readonly ReconciliationComparisonEngine _comparisonEngine;
    private readonly ReconciliationVerdictEvaluator _verdictEvaluator;

    public ReconcileEntityFieldValuesQueryHandler(
        ICustomFieldValueRepository customFieldValues,
        IEntityFieldValueRepository entityFieldValues,
        IFieldOptionRepository fieldOptions,
        IFieldVersionRepository fieldVersions,
        IEntityFieldValueOptionRepository entityFieldValueOptions,
        IValueTypeHandlerRegistry registry,
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _customFieldValues = customFieldValues;
        _entityFieldValues = entityFieldValues;
        _fieldOptions = fieldOptions;
        _fieldVersions = fieldVersions;
        _entityFieldValueOptions = entityFieldValueOptions;
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _l = localizer;

        _comparisonEngine = new ReconciliationComparisonEngine(registry);
        _verdictEvaluator = new ReconciliationVerdictEvaluator();
    }

    public async Task<Result<ReconciliationReport>> Handle(
        ReconcileEntityFieldValuesQuery request,
        CancellationToken ct
    )
    {
        if (
            !(
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["customFields.backfill.forbiddenNotSuperAdmin"]
            );
        }

        if (
            request.EntityTypeKey is { } requestedEntityTypeKey
            && _entityTypes.Get(requestedEntityTypeKey) is null
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = requestedEntityTypeKey }]
            );
        }

        var sourceValues = await _customFieldValues.AsNoTrackingIgnoreFilters().ToListAsync(ct);
        var targetValues = await _entityFieldValues.AsNoTrackingIgnoreFilters().ToListAsync(ct);

        if (request.EntityTypeKey is { } entityTypeKey)
        {
            sourceValues = sourceValues.Where(v => v.EntityTypeKey == entityTypeKey).ToList();
            targetValues = targetValues.Where(v => v.EntityTypeKey == entityTypeKey).ToList();
        }

        if (request.TenantId is { } tenantId)
        {
            sourceValues = sourceValues
                .Where(v => v.TenantId == tenantId || v.TenantId == null)
                .ToList();
            targetValues = targetValues
                .Where(v => v.TenantId == tenantId || v.TenantId == null)
                .ToList();
        }

        var targetById = targetValues.ToDictionary(v => v.Id);

        var definitionIds = sourceValues
            .Select(v => v.CustomFieldId)
            .Concat(targetValues.Select(v => v.FieldDefinitionId))
            .Distinct()
            .ToList();
        var versions = await _fieldVersions.GetByDefinitionIdsAsync(definitionIds, ct);

        var definitionIdsWithPublishedVersion = versions
            .Where(v => v.Status == FieldVersionStatus.Published)
            .Select(v => v.FieldDefinitionId)
            .ToHashSet();

        var unfilteredSourceValueCount = sourceValues.Count;

        var filteredSource = sourceValues
            .Where(v => definitionIdsWithPublishedVersion.Contains(v.CustomFieldId))
            .ToList();

        var sourceValuesExcludedNoDefinitionTwin =
            unfilteredSourceValueCount - filteredSource.Count;
        var valueTypeByVersionId = versions.ToDictionary(v => v.Id, v => v.ValueType);

        var targetOptionLabels = (
            await _fieldOptions.AsNoTrackingIgnoreFilters().ToListAsync(ct)
        ).ToDictionary(o => o.Id, o => o.LabelEn);

        var childOptionsByParentId = (
            await _entityFieldValueOptions.AsNoTrackingIgnoreFilters().ToListAsync(ct)
        )
            .GroupBy(o => o.EntityFieldValueId)
            .ToDictionary(g => g.Key, g => g.OrderBy(o => o.SortOrder).ToList());

        var comparison = _comparisonEngine.Compare(
            sourceValues,
            targetById,
            valueTypeByVersionId,
            targetOptionLabels,
            childOptionsByParentId
        );

        return _verdictEvaluator.Evaluate(
            request,
            unfilteredSourceValueCount,
            sourceValuesExcludedNoDefinitionTwin,
            filteredSource,
            sourceValues,
            targetValues,
            targetById,
            comparison
        );
    }
}
