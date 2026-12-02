using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// What applying a binding did to the target field version's option rows.
/// </summary>
/// <param name="Inserted">Set items that had no row on this field version yet.</param>
/// <param name="Updated">Set-owned rows whose label, colour, icon, order or status had drifted.</param>
/// <param name="Deactivated">
/// Set-owned rows whose source item is gone from the target version. Deactivated, never deleted:
/// stored values still reference them and must stay readable.
/// </param>
/// <param name="Untouched">Set-owned rows already identical to their source item.</param>
/// <param name="PreservedLocalOptions">
/// Hand-authored rows left completely alone. Reported so an admin can be told what survived.
/// </param>
/// <summary>
/// Represents the OptionSetBindingResult type.
/// </summary>
public sealed record OptionSetBindingResult(
    int Inserted,
    int Updated,
    int Deactivated,
    int Untouched,
    int PreservedLocalOptions
);

/// <summary>
/// Bind a field version to a published option-set version for the FIRST time, materialising the set's
/// items into that field version's own <c>FieldOption</c> rows.
///
/// <para>
/// <b>Refuses when a hand-authored option would be overwritten.</b> The handler calls
/// <see cref="OptionSetMaterialiser.FindLocalKeyCollisions"/> before it plans anything and returns the
/// offending keys rather than writing. A materialised row takes its key straight from the source item,
/// so a clash is a real conflict an admin has to resolve by renaming their own option -- a decision
/// only they can make.
/// </para>
///
/// <para>
/// Refuses when the field version is already bound. Rebinding is a separate, explicitly-named command
/// because it is the operation that can deactivate rows a tenant is already using, and it should not
/// be reachable by re-sending a create.
/// </para>
/// </summary>
public sealed record BindOptionSetCommand(string FieldVersionId, string OptionSetVersionId)
    : ICommand<OptionSetBindingResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Move an already-bound field version to a different option-set version -- the deliberate act that
/// lets a field follow a set's newer item list, since publishing never moves anything on its own.
///
/// <para>
/// Same collision refusal as <see cref="BindOptionSetCommand"/>, and the same reconcile rules: rows
/// are matched by provenance (<c>FieldOption.OptionSetItemId</c>) so a renamed or reordered item
/// updates in place and every stored <c>ValueOptionId</c> pointing at it keeps resolving. Rows whose
/// source item is absent from the new version are deactivated, never deleted.
/// </para>
/// </summary>
public sealed record RebindOptionSetCommand(string FieldVersionId, string OptionSetVersionId)
    : ICommand<OptionSetBindingResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Stop a field version following a shared set. Clears the binding and leaves every option row
/// exactly as it is, provenance included.
///
/// <para>
/// <b>Why the rows are not touched.</b> Deactivating the set-owned rows would silently empty the
/// field's picker while every stored value remains perfectly valid. Adopting them instead -- clearing
/// <c>OptionSetItemId</c> so they become hand-authored -- would make a later rebind collide with
/// itself on every single key, turning a reversible administrative choice into a one-way door.
/// Leaving them untouched is the only option that neither loses data nor blocks a rebind.
/// </para>
///
/// <para>
/// Provenance is retained on purpose. It records where each row came from, which stays true after
/// unbinding, and it is what lets a later rebind reconcile these rows instead of duplicating them.
/// Nothing follows the set automatically in the meantime: materialisation only ever happens when a
/// bind or rebind command is issued.
/// </para>
/// </summary>
public sealed record UnbindOptionSetCommand(string FieldVersionId)
    : ICommand<OptionSetBindingResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}
