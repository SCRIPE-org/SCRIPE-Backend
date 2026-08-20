using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using AstraFlow.Mediator;

namespace CustomFields.Application.Queries;

/// <summary>
/// Exports custom-field DEFINITIONS as an XLSX workbook — Wave 6 row 6.4.
///
/// <para>
/// Definitions only. The VALUE export capability C08 describes is blocked on prerequisite P-1 — see
/// <c>ICustomFieldDefinitionExportService</c>.
/// </para>
///
/// <para>
/// Not <c>ICacheable</c>. An export is a point-in-time snapshot an admin may be about to act on or
/// hand to someone else; serving a cached workbook would silently date it.
/// </para>
/// </summary>
/// <param name="EntityTypeKey">
/// Restrict to one entity type, or null for every entity type the caller can see. Validated against
/// the registry when supplied, so a typo returns a clear error instead of an empty workbook that
/// looks like "no fields exist".
/// </param>
public sealed record ExportCustomFieldDefinitionsQuery(string? EntityTypeKey = null)
    : IQuery<Result<ExportResult>>;
