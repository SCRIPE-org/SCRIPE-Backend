using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for BackfillEntityFieldValuesCommand. See the command's own doc
/// comment and reports/SCRIPE_CustomFields_Wave1_Step1.3_DualWrite_Pre_Plan_Analysis.md
/// §2 (ruling D16) for the full reasoning behind this being a SEPARATE
/// mechanism from Task 5's live dual-write: real value volume (definitions
/// x host records, no quota anywhere on CustomFieldValue row count) can be
/// 2-3 orders of magnitude larger than Step 1.2's definitions-only volume,
/// so this batches SaveChangesAsync every 500 rows on ONE shared DbContext
/// for the whole run -- deliberately NOT Step 1.2's per-row DI-scope idiom
/// (BackfillFieldDefinitionsCommandHandler), which would mean a separate
/// transaction (and a separate DB connection) per value row at a volume
/// where that is not viable. A batch that fails is caught, logged, and
/// every row in that batch is recorded as a failure -- coarser granularity
/// than Step 1.2's per-row isolation, a deliberate, disclosed trade for the
/// volume difference (see the analysis doc's D16 reasoning).
///
/// Idempotent by construction: EntityFieldValue.Id is the source
/// CustomFieldValue.Id reused verbatim (same convention as Step 1.2's
/// FieldDefinition.Id = CustomField.Id), so a re-run's only idempotency
/// check is a single id-existence lookup.
///
/// D12 applies here identically to Task 5's live dual-write: for Select
/// values, both ValueText and ValueOptionId are written, so an unmatched
/// label never loses data.
/// </summary>
public sealed class BackfillEntityFieldValuesCommandHandler
    : IRequestHandler<BackfillEntityFieldValuesCommand, Result<BackfillEntityFieldValuesResult>>
{
    private const int BatchSize = 500;

    private readonly ICustomFieldValueRepository _customFieldValues;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IEntityFieldValueRepository _entityFieldValues;
    private readonly ICurrentUser _currentUser;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILogger<BackfillEntityFieldValuesCommandHandler> _logger;
    private readonly ILocalizer _l;

    public BackfillEntityFieldValuesCommandHandler(
        ICustomFieldValueRepository customFieldValues,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IEntityFieldValueRepository entityFieldValues,
        ICurrentUser currentUser,
        ICustomFieldsUnitOfWork unitOfWork,
        ILogger<BackfillEntityFieldValuesCommandHandler> logger,
        ILocalizer localizer)
    {
        _customFieldValues = customFieldValues;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _entityFieldValues = entityFieldValues;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _l = localizer;
    }

    public async Task<Result<BackfillEntityFieldValuesResult>> Handle(
        BackfillEntityFieldValuesCommand request, CancellationToken ct)
    {
        // Defense in depth: the endpoint is [PermissionRequired] + [AdminOnly],
        // but a dangerous one-shot data operation re-checks server-side
        // authority in the handler too -- same idiom
        // BackfillFieldDefinitionsCommandHandler uses.
        if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.backfill.forbiddenNotSuperAdmin"]);
        }

        // Cross-tenant historical read: IgnoreQueryFilters (via the base
        // repository's AsNoTrackingIgnoreFilters()) also drops the soft-delete
        // filter, so a soft-deleted CustomFieldValue would be picked up here
        // too. ICustomFieldValueRepository has no dedicated "live only" bulk
        // reader the way IFieldDefinitionRepository does not either at this
        // layer -- same base-interface-method pattern
        // BackfillFieldDefinitionsCommandHandler used before Step 1.2 added
        // ICustomFieldRepository.GetAllLiveIgnoringTenantAsync.
        var sourceValues = await _customFieldValues.AsNoTrackingIgnoreFilters().ToListAsync(ct);

        var definitionIds = (await _fieldDefinitions.GetAllIdsIgnoringTenantAsync(ct)).ToHashSet();

        // GetByDefinitionIdsAsync returns every non-deleted FieldVersion for
        // these definitions across ALL Status values (Draft/Published/
        // Deprecated/Archived), not just the current one -- a bare
        // .ToDictionary(v => v.FieldDefinitionId) would throw
        // ArgumentException the instant any definition has 2+ FieldVersion
        // rows, which would abort this entire one-shot run (not just one
        // row) since this lookup runs once before the per-row loop even
        // starts. Nothing in this task's own scope can produce that yet
        // (Step 1.2's backfill and Task 4's Create-handler each mint exactly
        // one bundle), but the schema is explicitly built for it -- filter
        // to Published and pick the latest by VersionNumber, same defensive
        // shape SaveEntityCustomFieldValuesCommandHandler already uses for
        // this exact lookup.
        var versionsByDefinitionId = (await _fieldVersions
                .GetByDefinitionIdsAsync(definitionIds, ct))
            .Where(v => v.Status == FieldVersionStatus.Published)
            .GroupBy(v => v.FieldDefinitionId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.VersionNumber).First());

        var optionsByVersionId = (await _fieldOptions
                .GetByVersionIdsAsync(versionsByDefinitionId.Values.Select(v => v.Id).ToList(), ct))
            .GroupBy(o => o.FieldVersionId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<FieldOption>)g.ToList());

        var alreadyMigrated = (await _entityFieldValues.GetAllIdsIgnoringTenantAsync(ct)).ToHashSet();

        var created = 0;
        var skippedMigrated = 0;
        var skippedNoTwin = 0;
        var failures = new List<BackfillValueFailureDetail>();
        var pendingInBatch = 0;

        foreach (var source in sourceValues)
        {
            if (alreadyMigrated.Contains(source.Id))
            {
                skippedMigrated++;
                continue;
            }

            if (!versionsByDefinitionId.TryGetValue(source.CustomFieldId, out var version))
            {
                // No FieldDefinition/FieldVersion twin exists for this
                // value's owning CustomField -- the owning definition was
                // never backfilled by Step 1.2 (soft-deleted at that time)
                // or was created after Step 1.2's backfill and before Task
                // 4 shipped. Not a failure: re-running the Step 1.2
                // backfill command closes the definition-side gap, and a
                // subsequent run of THIS command then picks the value up.
                skippedNoTwin++;
                continue;
            }

            try
            {
                var efv = new EntityFieldValue
                {
                    Id = source.Id,
                    TenantId = source.TenantId,
                    EntityTypeKey = source.EntityTypeKey,
                    OwnerEntityId = source.OwnerEntityId,
                    FieldDefinitionId = source.CustomFieldId,
                    FieldVersionId = version.Id,
                    ConcurrencyStamp = Guid.NewGuid(),
                };

                if (version.ValueType == CustomFieldValueType.Select && source.ValueText is not null)
                {
                    // D12: write BOTH ValueText and ValueOptionId.
                    efv.ValueText = source.ValueText;
                    if (optionsByVersionId.TryGetValue(version.Id, out var candidateOptions))
                    {
                        // Duplicate LabelEn across two options of the same version is
                        // legal (positional keys, not label-derived) -- ordering by
                        // SortOrder before FirstOrDefault makes the match deterministic
                        // (lowest SortOrder / display order wins), same tie-break
                        // SaveEntityCustomFieldValuesCommandHandler's own dual-write uses
                        // for this exact lookup, instead of depending on
                        // GetByVersionIdsAsync's unspecified row order.
                        efv.ValueOptionId = candidateOptions
                            .OrderBy(o => o.SortOrder)
                            .FirstOrDefault(o => string.Equals(o.LabelEn, source.ValueText, StringComparison.Ordinal))
                            ?.Id;
                    }
                }
                else
                {
                    efv.ValueText = source.ValueText;
                    efv.ValueNumber = source.ValueNumber;
                    efv.ValueBoolean = source.ValueBoolean;
                    efv.ValueDate = source.ValueDate;
                }

                await _entityFieldValues.AddAsync(efv, ct);
                created++;
                pendingInBatch++;

                if (pendingInBatch >= BatchSize)
                {
                    await _unitOfWork.SaveChangesAsync(ct);
                    pendingInBatch = 0;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Value backfill failed for CustomFieldValue {CustomFieldValueId} (tenant {TenantId}, entity type {EntityTypeKey}, definition {CustomFieldId})",
                    source.Id, source.TenantId, source.EntityTypeKey, source.CustomFieldId);
                failures.Add(new BackfillValueFailureDetail(
                    source.Id, source.TenantId, source.EntityTypeKey, source.CustomFieldId, ex.GetBaseException().Message));
            }
        }

        if (pendingInBatch > 0)
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return new BackfillEntityFieldValuesResult(
            SourceValuesScanned: sourceValues.Count,
            ValuesCreated: created,
            ValuesSkippedAlreadyMigrated: skippedMigrated,
            ValuesSkippedNoDefinitionTwin: skippedNoTwin,
            ValuesFailed: failures.Count,
            Failures: failures);
    }
}
