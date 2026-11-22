using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace CustomFields.Application.Commands;

/// <summary>
/// One-shot, re-runnable backfill of <c>FieldGroup.StableKey</c> — Wave 6 row 6.5.
///
/// WHY A COMMAND AND NOT A MIGRATION
/// ---------------------------------
/// The key is derived from a label by a slugifier with collision handling. Writing that three times
/// in three SQL dialects, inside migration files no test can reach, is how this module's own
/// <c>MoveDateValuesToDateOnly</c> and <c>BackfillFieldDefinitions</c> commands came to exist. One
/// tested C# implementation, invoked once per environment.
///
/// EXPAND â†’ BACKFILL â†’ CONTRACT
/// ----------------------------
/// The column ships NULLABLE first, this command fills it, and only then does a second migration make
/// it required and add the unique index. Running the contract migration before this command has
/// executed in an environment will fail on the NOT NULL — which is the correct failure: the
/// alternative is a silent default that hands every group the same key.
///
/// RE-RUNNABLE, AND IDEMPOTENT IN THE STRONGER SENSE
/// -------------------------------------------------
/// Rows that already have a key are skipped, so a second run is a no-op. And because the sweep is
/// ordered by <c>(CreatedAt, Id)</c>, an interrupted run resumed later assigns the SAME suffixes it
/// would have the first time — two environments starting from the same data end up byte-identical,
/// which is what makes an exported bundle portable between them.
/// </summary>
public sealed record BackfillFieldGroupStableKeysCommand
    : ICommand<FieldGroupStableKeyBackfillResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    // Feature-gated and cache-invalidating exactly like BackfillFieldDefinitionsCommand and
    // SweepOrphanedFieldDefinitionTwinsCommand, its two nearest neighbours. Core's
    // FeatureGatePolicyTests requires every command to either declare a gate or be explicitly
    // excluded, and it caught this one -- following the siblings rather than adding an exclusion is
    // the point of that test.
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// What the backfill did.
/// </summary>
/// <param name="Examined">Rows inspected across every tenant, including soft-deleted ones.</param>
/// <param name="Assigned">Rows given a key by this run.</param>
/// <param name="AlreadyHadKey">
/// Rows skipped because they already had one. On a second run this equals <paramref name="Examined"/>,
/// which is the signal that the backfill is complete and the contract migration can be applied.
/// </param>
/// <param name="Collisions">
/// How many assigned keys needed a numeric suffix because a label collided within the same
/// (tenant, entity type). Reported rather than hidden: a high number means the labels in that
/// environment are not as distinctive as whoever reads an export will assume.
/// </param>
/// <summary>
/// Represents the FieldGroupStableKeyBackfillResult type.
/// </summary>
public sealed record FieldGroupStableKeyBackfillResult(
    int Examined,
    int Assigned,
    int AlreadyHadKey,
    int Collisions
);
