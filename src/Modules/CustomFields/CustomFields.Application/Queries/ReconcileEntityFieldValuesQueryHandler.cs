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

        var sourceBatch = await sourceQuery
            .OrderBy(v => v.Id)
            .Take(MaxReconciliationRows + 1)
            .ToListAsync(ct);
        var targetBatch = await targetQuery
            .OrderBy(v => v.Id)
            .Take(MaxReconciliationRows + 1)
            .ToListAsync(ct);

        var overflowReasons = new List<string>();
        var sourceTruncated = sourceBatch.Count > MaxReconciliationRows;
        var targetTruncated = targetBatch.Count > MaxReconciliationRows;
        if (sourceTruncated)
        {
            overflowReasons.Add(
                $"Source value count exceeded the {MaxReconciliationRows} row safety cap; narrow the reconciliation scope before assessing readiness."
            );
        }
        if (targetTruncated)
        {
            overflowReasons.Add(
                $"Target value count exceeded the {MaxReconciliationRows} row safety cap; narrow the reconciliation scope before assessing readiness."
            );
        }

        var sourceValues = sourceTruncated
            ? sourceBatch.Take(MaxReconciliationRows).ToList()
            : sourceBatch;
        var targetValues = targetTruncated
            ? targetBatch.Take(MaxReconciliationRows).ToList()
            : targetBatch;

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
        var targetOptionLabels = new Dictionary<Guid, string>();
        if (versionIds.Count > 0)
        {
            foreach (var versionChunk in versionIds.Chunk(500))
            {
                var chunkOptions = await _fieldOptions
                    .AsNoTrackingIgnoreFilters()
                    .Where(o => !o.IsDeleted && versionChunk.Contains(o.FieldVersionId))
                    .ToListAsync(ct);
                foreach (var opt in chunkOptions)
                {
                    targetOptionLabels[opt.Id] = opt.LabelEn;
                }
            }
        }
        else if (request.TenantId is { } optTenantId)
        {
            var optBatch = await _fieldOptions
                .AsNoTrackingIgnoreFilters()
                .Where(o => !o.IsDeleted && (o.TenantId == optTenantId || o.TenantId == null))
                .OrderBy(o => o.Id)
                .Take(MaxReconciliationRows + 1)
                .ToListAsync(ct);
            if (optBatch.Count > MaxReconciliationRows)
            {
                overflowReasons.Add(
                    $"Field option lookup exceeded the {MaxReconciliationRows} row safety cap; verdict is not assessable."
                );
            }
            foreach (var opt in optBatch.Take(MaxReconciliationRows))
            {
                targetOptionLabels[opt.Id] = opt.LabelEn;
            }
        }

        var targetEntityValueIds = targetById.Keys.ToList();
        var allChildOptions = new List<EntityFieldValueOption>();
        if (targetEntityValueIds.Count > 0)
        {
            foreach (var parentChunk in targetEntityValueIds.Chunk(500))
            {
                var chunkChildren = await _entityFieldValueOptions
                    .AsNoTrackingIgnoreFilters()
                    .Where(o => !o.IsDeleted && parentChunk.Contains(o.EntityFieldValueId))
                    .ToListAsync(ct);
                allChildOptions.AddRange(chunkChildren);
            }
        }

        var childOptionsByParentId = allChildOptions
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
            comparison,
            overflowReasons
        );
    }
}
