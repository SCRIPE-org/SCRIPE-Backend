using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CustomFields.Application.Commands;

/// <summary>
/// Wave 1 Step 1.3 historical value backfill (design spec §8, ruled in
/// reports/SCRIPE_CustomFields_Wave1_Step1.3_DualWrite_Pre_Plan_Analysis.md
/// §2, ruling D16). One-shot, idempotent, SuperAdmin-only. Copies every live
/// CustomFieldValue into EntityFieldValue for definitions that already have
/// a FieldDefinition/FieldVersion twin (Step 1.2's backfill or Task 4's
/// inline creation). Safe to run repeatedly -- already-copied rows are
/// skipped by id, and re-running after Task 4 ships closes any narrow gap
/// left by fields created between Step 1.2's backfill and this step going
/// live.
/// </summary>
public sealed record BackfillEntityFieldValuesCommand
    : ICommand<BackfillEntityFieldValuesResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Summary of one historical-value-backfill run. SourceValuesScanned = every
/// live CustomFieldValue row read (cross-tenant). ValuesCreated +
/// ValuesSkippedAlreadyMigrated + ValuesSkippedNoDefinitionTwin +
/// ValuesFailed always sums to SourceValuesScanned.
/// </summary>
public sealed record BackfillEntityFieldValuesResult(
    int SourceValuesScanned,
    int ValuesCreated,
    int ValuesSkippedAlreadyMigrated,
    int ValuesSkippedNoDefinitionTwin,
    int ValuesFailed,
    IReadOnlyList<BackfillValueFailureDetail> Failures
);

/// <summary>
/// One source CustomFieldValue row that failed to backfill. "Log every
/// unmatched value; drop nothing" (design spec §4.1) applied to values: a
/// failure here never aborts the run for other rows (see the handler's
/// per-batch try/catch) and is always surfaced here, never silently
/// swallowed.
/// </summary>
public sealed record BackfillValueFailureDetail(
    Guid SourceCustomFieldValueId,
    Guid? TenantId,
    string EntityTypeKey,
    Guid CustomFieldId,
    string ErrorMessage
);
