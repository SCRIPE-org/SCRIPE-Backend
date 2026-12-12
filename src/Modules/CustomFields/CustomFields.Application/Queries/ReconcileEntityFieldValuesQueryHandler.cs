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
/// Handler for ReconcileEntityFieldValuesQuery — read-only comparison of
/// CustomFieldValue (legacy shape) against EntityFieldValue (versioned shape)
/// with optional entity-type and tenant scope filtering and full
/// Text/Number/Boolean/Date/MultiSelect scalar-equality verification.
/// </summary>
public sealed class ReconcileEntityFieldValuesQueryHandler
    : IRequestHandler<ReconcileEntityFieldValuesQuery, Result<ReconciliationReport>>
{
    private const int MaxReconciliationRows = 50_000;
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

        var sourceQuery = _customFieldValues.AsNoTrackingIgnoreFilters().Where(v => !v.IsDeleted);
        var targetQuery = _entityFieldValues.AsNoTrackingIgnoreFilters().Where(v => !v.IsDeleted);

        if (request.EntityTypeKey is { } entityTypeKey)
        {
            sourceQuery = sourceQuery.Where(v => v.EntityTypeKey == entityTypeKey);
            targetQuery = targetQuery.Where(v => v.EntityTypeKey == entityTypeKey);
        }

        if (request.TenantId is { } tenantId)
        {
            sourceQuery = sourceQuery.Where(v => v.TenantId == tenantId || v.TenantId == null);
            targetQuery = targetQuery.Where(v => v.TenantId == tenantId || v.TenantId == null);
        }

        var sourceValues = await sourceQuery.Take(MaxReconciliationRows).ToListAsync(ct);
        var targetValues = await targetQuery.Take(MaxReconciliationRows).ToListAsync(ct);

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

        var versionIds = versions.Select(v => v.Id).Distinct().ToList();
        var optionsQuery = _fieldOptions.AsNoTrackingIgnoreFilters().Where(o => !o.IsDeleted);
        if (versionIds.Count > 0)
        {
            optionsQuery = optionsQuery.Where(o => versionIds.Contains(o.FieldVersionId));
        }
        else if (request.TenantId is { } optTenantId)
        {
            optionsQuery = optionsQuery.Where(o => o.TenantId == optTenantId || o.TenantId == null);
        }

        var targetOptionLabels = (
            await optionsQuery.Take(MaxReconciliationRows).ToListAsync(ct)
        ).ToDictionary(o => o.Id, o => o.LabelEn);

        var targetEntityValueIds = targetById.Keys.ToList();
        var childOptionsQuery = _entityFieldValueOptions
            .AsNoTrackingIgnoreFilters()
            .Where(o => !o.IsDeleted);
        if (targetEntityValueIds.Count > 0)
        {
            childOptionsQuery = childOptionsQuery.Where(o =>
                targetEntityValueIds.Contains(o.EntityFieldValueId)
            );
        }
        else if (request.TenantId is { } childTenantId)
        {
            childOptionsQuery = childOptionsQuery.Where(o =>
                o.TenantId == childTenantId || o.TenantId == null
            );
        }

        var childOptionsByParentId = (
            await childOptionsQuery.Take(MaxReconciliationRows).ToListAsync(ct)
        )
            .GroupBy(o => o.EntityFieldValueId)
            .ToDictionary(g => g.Key, g => g.OrderBy(o => o.SortOrder).ToList());

        var comparison = _comparisonEngine.Compare(
            filteredSource,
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
