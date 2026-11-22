using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CustomFields.Application.Commands;

/// <summary>
/// Wave 1 Step 1.5 Part A (D27(d)). One-shot, idempotent, SuperAdmin-only
/// repair-sync that re-mirrors every existing FieldDefinition/FieldVersion/
/// FieldOption twin against its live CustomField source's CURRENT state
/// (Label/Placeholder/SortOrder/IsRequired/IsActive/Options), fixing twins
/// created before this plan's Update dual-write (Task 3) shipped and so
/// never received any of its edits. Safe to run repeatedly -- re-syncing an
/// already-current twin just re-writes the same values.
///
/// Options reconcile uses the EXACT SAME positional in-place reconcile
/// pattern UpdateCustomFieldCommandHandler uses (Task 3, twice fixed): match
/// existing options to desired options by Key, update matches in place
/// preserving Id, add only new keys, mark surplus Deactivated -- NEVER
/// DeleteRange/soft-delete. FieldOption's (FieldVersionId, Key) unique index
/// has no HasFilter on any of the 3 providers, so a soft-deleted row still
/// occupies its key; a naive delete-all/add-all repair would throw a
/// DbUpdateException on the very next re-run that reintroduces the same key
/// -- the exact bug class Task 3's first draft hit.
/// </summary>
public sealed record RepairFieldDefinitionTwinsCommand
    : ICommand<RepairSyncResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Summary of one repair-sync run. TwinsRepaired counts every row in a
/// successfully-flushed batch (attempted-and-persisted semantics, same
/// counting philosophy as BackfillEntityFieldValuesResult.ValuesCreated) --
/// it does NOT mean the row's data actually differed from before; re-running
/// against an already-current twin still counts it here. TwinsSkippedNoTwin
/// is a live CustomField with no FieldDefinition twin yet (Step 1.2's
/// backfill or Task 4's Create-time dual-write never ran for it) -- not a
/// failure, re-running the definitions backfill closes that gap.
/// </summary>
public sealed record RepairSyncResult(
    int TwinsRepaired,
    int TwinsSkippedNoTwin,
    IReadOnlyList<RepairFailureDetail> Failures
);

/// <summary>
/// One twin that failed to repair-sync. Every row in the failed batch is
/// recorded (not just the one whose iteration triggered the flush) -- same
/// batch-level failure granularity BackfillEntityFieldValuesCommandHandler's
/// own doc comment discloses as the trade for not doing per-row isolation.
/// </summary>
public sealed record RepairFailureDetail(Guid CustomFieldId, string ErrorMessage);
