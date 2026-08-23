using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Commands;

/// <summary>
/// Imports a portable custom-field schema bundle -- Wave 6 row 6.5's IMPORT half, counterpart to
/// <see cref="Queries.ExportSchemaQueryHandler"/>.
///
/// <para>
/// Takes the EXACT <see cref="SchemaBundle"/> shape the export produces -- same natural keys,
/// same <c>FormatVersion</c> gate, no Guids, no encrypted ids. A caller round-trips a bundle by
/// exporting it from one environment and posting it back here (to the same environment, a
/// different tenant, or a different deployment entirely) unchanged.
/// </para>
///
/// <para>
/// <b>Scope: field groups and their member fields, not the whole bundle.</b> This command walks
/// <see cref="SchemaBundle.Groups"/> and, for each group it creates, also creates every
/// <see cref="SchemaDefinition"/> in <see cref="SchemaBundle.Definitions"/> whose
/// <c>GroupStableKey</c> names that group. A definition with a null <c>GroupStableKey</c>, or one
/// naming a group not present in this bundle's own <c>Groups</c> list, is not imported by this
/// command -- ungrouped-definition import is a deliberate carry-forward, not an oversight; see this
/// file's own commit for the follow-up this was flagged under.
/// </para>
///
/// <para>
/// <b>DECIDED COLLISION POLICY (not a design choice this handler can reinterpret).</b> When the
/// bundle names a <c>StableKey</c> that already exists on a live field group for that entity type
/// -- checked the SAME way <see cref="CreateFieldGroupCommandHandler"/> checks it, via
/// <c>IFieldGroupRepository.StableKeyExistsAsync</c>, which deliberately still counts a
/// soft-deleted row -- that group is REFUSED: nothing is created or updated for it, and the outcome
/// is reported as Skipped, not Failed. A stale or wrong export file must never be able to silently
/// reconfigure a live, in-use field group. Only a genuinely new <c>StableKey</c> creates anything.
/// </para>
///
/// <para>
/// <b>One transaction per call.</b> Every group this call decides to create -- and every field
/// under it -- is staged onto the shared <see cref="Abstractions.ICustomFieldsUnitOfWork"/> and
/// committed with exactly one <c>SaveChangesAsync</c>. A Skip is a normal, expected outcome for one
/// group and never blocks any other group in the same call from being Created. Only a genuinely
/// unexpected failure at save time (e.g. a race losing a uniqueness check) voids the WHOLE call --
/// there is no partial commit.
/// </para>
///
/// <para>
/// <b>Permission-gated as a bulk create, not a new authorization concept.</b> Importing creates
/// field groups and custom fields, so the endpoint carries both
/// <c>custom-field-groups.create</c> and <c>custom-fields.create</c> -- the exact two permissions
/// <see cref="CreateFieldGroupCommandHandler"/> and <see cref="CreateCustomFieldCommandHandler"/>
/// already gate their own single-row creates behind. ASP.NET Core combines multiple
/// <c>[PermissionRequired]</c> attributes on one action with AND semantics, so a caller needs both.
/// </para>
/// </summary>
public sealed record ImportSchemaBundleCommand(SchemaBundle Bundle)
    : ICommand<ImportSchemaBundleResult>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>What happened to one field group in the bundle.</summary>
public enum ImportedGroupOutcome
{
    /// <summary>The group (and any of its fields the bundle described) was created.</summary>
    Created,

    /// <summary>
    /// Its <c>StableKey</c> already exists for that entity type. Nothing was created or updated --
    /// the decided collision policy, not a failure.
    /// </summary>
    Skipped,

    /// <summary>
    /// The group's <c>StableKey</c> was free, but the group or one of its fields failed a business
    /// rule (unregistered entity type, a Global flag the caller may not set, an invalid field
    /// definition, a field key already used elsewhere). Nothing was created for this group; other
    /// groups in the same call are unaffected.
    /// </summary>
    Failed,
}

/// <summary>The outcome for one <see cref="SchemaGroup"/> in the imported bundle.</summary>
/// <param name="EntityTypeKey">Echoes the bundle's own value, so a caller can match a result back to its input without re-deriving anything.</param>
/// <param name="StableKey">Echoes the bundle's own value.</param>
/// <param name="Outcome">Created, Skipped, or Failed -- see <see cref="ImportedGroupOutcome"/>.</param>
/// <param name="Reason">Localized explanation. Null only when <see cref="Outcome"/> is Created.</param>
/// <param name="FieldsCreated">
/// How many of the bundle's definitions were created under this group. Zero for Skipped and Failed,
/// and legitimately zero for a Created group that (like an exported empty group) carries no fields.
/// </param>
public sealed record ImportedGroupResult(
    string EntityTypeKey,
    string StableKey,
    ImportedGroupOutcome Outcome,
    string? Reason,
    int FieldsCreated);

/// <summary>
/// The full response: one entry per group in the input bundle, in the same order.
/// </summary>
public sealed record ImportSchemaBundleResult(IReadOnlyList<ImportedGroupResult> Groups)
{
    public int CreatedCount => Groups.Count(g => g.Outcome == ImportedGroupOutcome.Created);
    public int SkippedCount => Groups.Count(g => g.Outcome == ImportedGroupOutcome.Skipped);
    public int FailedCount => Groups.Count(g => g.Outcome == ImportedGroupOutcome.Failed);
}
