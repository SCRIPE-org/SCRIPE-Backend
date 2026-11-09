using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CustomFields.Application.Commands;

/// <summary>
/// Wave 1 Step 1.5 Part A (D28). One-shot, idempotent, SuperAdmin-only sweep
/// for the narrow window where a CustomField was soft-deleted BEFORE Step
/// 1.4's delete-twin dual-write shipped: its FieldDefinition twin was left
/// live even though the source is gone. Finds every soft-deleted CustomField
/// whose FieldDefinition twin (same reused Id, D2) is still non-deleted, and
/// soft-deletes the twin to match -- mirroring what
/// DeleteCustomFieldCommandHandler already does for a live delete.
///
/// One-directional by design: this only ever transitions an already
/// non-deleted twin to deleted, never the reverse, so it carries none of the
/// FieldOption unique-index re-entrancy risk RepairFieldDefinitionTwinsCommand's
/// own doc comment describes for the Options half of a repair-sync. Safe to
/// run repeatedly -- a twin already swept is simply not returned by the
/// non-deleted lookup on the next run.
/// </summary>
public sealed record SweepOrphanedFieldDefinitionTwinsCommand
    : ICommand<OrphanSweepResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Summary of one orphan-sweep run. TwinsSweptIds is bounded by the real
/// number of pre-Step-1.4 orphans in the system -- expected to be small,
/// unlike the value-backfill's result shape which deliberately omits a
/// per-row id list at much higher volume.
/// </summary>
public sealed record OrphanSweepResult(int TwinsSweptCount, IReadOnlyList<Guid> TwinsSweptIds);
