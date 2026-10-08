using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using AstraFlow.Mediator;

namespace CustomFields.Application.Queries;

/// <summary>
/// Exports custom-field DEFINITIONS as an XLSX workbook â€” Wave 6 row 6.4.
///
/// <para>
/// Definitions only. The VALUE export capability C08 describes lives in
/// <see cref="ExportCustomFieldValuesQuery"/> â€” it was blocked on prerequisite P-1 (per-record read
/// authorization for every registered entity type), which closed 2026-08-22, so it is no longer
/// missing rather than merely no longer blocked.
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
/// <summary>
/// Represents the ExportCustomFieldDefinitionsQuery type.
/// </summary>
public sealed record ExportCustomFieldDefinitionsQuery(string? EntityTypeKey = null)
    : IQuery<Result<ExportResult>>;
