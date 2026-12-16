using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Undoes one <see cref="ChangeFieldTypeCommand"/> run, restoring every value it converted (Wave 6
/// row 6.2's fourth gate clause: "restores the prior state exactly").
/// </summary>
/// <param name="JobRunId">
/// The handle returned by the change that is being undone. There is no way to list runs and no way to
/// discover one — a caller either has the handle from the operation they performed, or they do not get
/// to roll anything back. That is the whole access model for the snapshot store.
/// </param>
public sealed record RollbackFieldTypeChangeCommand(Guid JobRunId)
    : ICommand<RollbackFieldTypeChangeResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";

    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>The outcome of a type-change rollback.</summary>
/// <param name="SnapshotsFound">How many snapshots the run captured.</param>
/// <param name="Restored">How many values were written back.</param>
/// <param name="ValuesGone">
/// Snapshots whose value row no longer exists. Reported rather than treated as success.
/// </param>
/// <param name="Unreadable">
/// Snapshots whose payload could not be deserialized. Should always be zero.
/// </param>
/// <param name="TypeReverted">
/// Whether the field's declared type was moved back. False when the snapshots disagree about which
/// field they came from or no rows could be restored.
/// </param>
public sealed record RollbackFieldTypeChangeResult(
    int SnapshotsFound,
    int Restored,
    int ValuesGone,
    int Unreadable,
    bool TypeReverted
);
