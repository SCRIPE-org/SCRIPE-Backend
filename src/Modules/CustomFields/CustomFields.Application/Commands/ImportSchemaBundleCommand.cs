using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Commands;

/// <summary>
/// Legacy v1 JSON schema-import command retained only for API compatibility while schema portability
/// is quarantined. Its bundle cannot distinguish platform-only definitions from globally visible
/// definitions safely. The handler therefore returns the stable
/// <c>CUSTOM_FIELDS_SCHEMA_PORTABILITY_TEMPORARILY_DISABLED</c> conflict before inspecting the bundle
/// or touching authorization context, registries, repositories, or the unit of work.
///
/// <para>
/// The endpoint retains both existing bulk-create permissions,
/// <c>custom-field-groups.create</c> and <c>custom-fields.create</c> -- the exact two permissions
/// used by the legacy contract. ASP.NET Core combines multiple
/// <c>[PermissionRequired]</c> attributes on one action with AND semantics, so a caller needs both.
/// </para>
/// </summary>
public sealed record ImportSchemaBundleCommand(SchemaBundle Bundle)
    : ICommand<ImportSchemaBundleResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>What happened to one field group in the bundle.</summary>
/// <summary>
/// Represents the ImportedGroupOutcome type.
/// </summary>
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
/// <summary>
/// Represents the ImportedGroupResult type.
/// </summary>
public sealed record ImportedGroupResult(
    string EntityTypeKey,
    string StableKey,
    ImportedGroupOutcome Outcome,
    string? Reason,
    int FieldsCreated
);

/// <summary>
/// The full response: one entry per group in the input bundle, in the same order.
/// </summary>
public sealed record ImportSchemaBundleResult(IReadOnlyList<ImportedGroupResult> Groups)
{
    public int CreatedCount => Groups.Count(g => g.Outcome == ImportedGroupOutcome.Created);
    public int SkippedCount => Groups.Count(g => g.Outcome == ImportedGroupOutcome.Skipped);
    public int FailedCount => Groups.Count(g => g.Outcome == ImportedGroupOutcome.Failed);
}
