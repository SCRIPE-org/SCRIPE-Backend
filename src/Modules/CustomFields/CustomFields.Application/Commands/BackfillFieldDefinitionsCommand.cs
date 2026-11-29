using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CustomFields.Application.Commands;

/// <summary>
/// Wave 1 Step 1.2 (Backfill, definitions-only). One-shot, idempotent,
/// SuperAdmin-only. See BackfillFieldDefinitionsCommandHandler's doc comment
/// and reports/SCRIPE_CustomFields_Wave1_Step1.2_Backfill_Pre_Plan_Analysis.md
/// §7 for the full ruling this command implements (D1-D2, D4, D6-D8).
/// No parameters -- this reads every live CustomField row and derives
/// everything else from that plus the current caller's identity.
/// </summary>
public sealed record BackfillFieldDefinitionsCommand
    : ICommand<BackfillFieldDefinitionsResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Summary of one backfill run. SourceFieldsScanned = every live CustomField
/// row read (D6). DefinitionsCreated + DefinitionsSkippedAlreadyMigrated +
/// DefinitionsFailed always sums to SourceFieldsScanned.
/// </summary>
public sealed record BackfillFieldDefinitionsResult(
    int SourceFieldsScanned,
    int DefinitionsCreated,
    int DefinitionsSkippedAlreadyMigrated,
    int OptionsCreated,
    int DefinitionsFailed,
    IReadOnlyList<BackfillFailureDetail> Failures
);

/// <summary>
/// One source CustomField row that failed to backfill. "Log every unmatched
/// value; drop nothing" (design spec §4.1) applied to definitions: a failure
/// here never aborts the run for other rows (see the handler's per-row try/
/// catch) and is always surfaced here, never silently swallowed.
/// </summary>
public sealed record BackfillFailureDetail(
    Guid SourceCustomFieldId,
    Guid? TenantId,
    string EntityTypeKey,
    string Key,
    string ErrorMessage
);
