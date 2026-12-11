using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// Exports custom-field STORED VALUES for one entity type as a governed workbook/report (XLSX/PDF/CSV) — Wave 6 row 6.4's
/// completion. <see cref="ExportCustomFieldDefinitionsQuery"/> exports configuration (what fields
/// exist); this exports data (what was actually recorded against real records).
///
/// <para>
/// Was blocked on prerequisite P-1 — Wave 4's exit gate that a caller without a target's read
/// permission must not be able to enumerate a single record through search, resolve, definition
/// creation, or export. P-1 closed 2026-08-22 (per-record read authorization landed for every
/// registered entity type via <c>IEntityLookupRegistry</c>), so this builds on that rather than
/// re-deriving its own scoping rule.
/// </para>
///
/// <para>
/// ONE ENTITY TYPE, NOT OPTIONALLY EVERY TYPE. Unlike the definitions export,
/// <see cref="EntityTypeKey"/> is required. A definitions export can meaningfully span every type
/// because "get every definition the caller may see" is one repository read; a values export instead
/// enumerates ACTUAL RECORDS through <c>IEntityLookupRegistry</c>, which is keyed to a single
/// registered entity type per call — there is no "every type at once" shape to ask it for, and
/// pretending there were would mean silently looping every registered type per request.
/// </para>
///
/// <para>
/// SCOPING: the SAME <c>IDataScopeService</c> / <c>IEntityLookupProvider</c> machinery Wave 4/4.2
/// already uses for per-record read authorization, via <c>IEntityLookupRegistry.SearchAsync</c> — not
/// a second rule invented for this row. Every owner record this export walks is one the caller could
/// already page through in a picker for that same entity type: registered, permitted at
/// <c>{PermissionResource}.view</c>, scope-resolved (own/hierarchy/context/all-tenants), read through
/// the owning module's own tenant- and soft-delete-filtered repository, and re-checked against that
/// scope row by row.
/// </para>
///
/// <para>
/// LONG FORMAT: one row per (owner record, field) — not one column per field. A values export has no
/// fixed column set (fields differ per tenant, per entity type, and can be added after the fact), so a
/// wide layout would mean adding/removing spreadsheet columns as fields change; long format never
/// does. There is no existing column-per-field XLSX export elsewhere in this module to stay consistent
/// with — the closest wide shape, <c>GetBulkEntityCustomFieldValuesQueryHandler</c>'s response, is a
/// JSON payload for a live table, not a file — so this is a fresh choice, not a deviation from one.
/// </para>
///
/// <para>
/// RESTRICTED (FLS-Tier-1) FIELDS ARE OMITTED, exactly as they are omitted from
/// <c>GetEntityCustomFieldValuesQueryHandler</c>'s read and from the definitions export. Values are at
/// least as sensitive as definitions, so this is the one place a shortcut would be a real security
/// regression rather than a style choice — see the handler for the mutation-tested proof.
/// </para>
///
/// <para>
/// Not <c>ICacheable</c>, for the same reason as the definitions export: an export is a point-in-time
/// snapshot, and serving a cached workbook would silently date it.
/// </para>
/// </summary>
/// <param name="EntityTypeKey">
/// A key registered in <c>IEntityTypeRegistry</c>. Validated, so a typo returns a clear error instead
/// of an empty workbook that looks like "no values exist".
/// </param>
/// <param name="Locale">Optional caller locale (<c>en</c> or <c>ar</c>).</param>
/// <param name="Format">Requested document format (defaults to <see cref="DocumentFormat.Xlsx"/>).</param>
public sealed record ExportCustomFieldValuesQuery(
    string EntityTypeKey,
    string Locale = "en",
    DocumentFormat Format = DocumentFormat.Xlsx
) : IQuery<Result<ExportResult>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "CustomFields.Enabled";
}
