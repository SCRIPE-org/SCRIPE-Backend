using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for <see cref="ExportCustomFieldDefinitionsQuery"/> — Wave 6 row 6.4.
///
/// FIELD-LEVEL SECURITY IS APPLIED HERE, AND IT HAS TO BE
/// -----------------------------------------------------
/// <c>FieldProjectionMiddleware</c> enforces field restrictions by parsing a JSON response body and
/// deleting keys. It gates on <c>Content-Type: application/json</c>, so <b>no file response in this
/// product gets field-level security</b> — and it cannot: you do not delete a column from a
/// spreadsheet by editing text. That gap is recorded as finding F-4, and the middleware now throws
/// outside Production for any file endpoint that is not on its frozen inventory.
///
/// So this handler resolves restricted keys itself and OMITS those definitions, mirroring
/// <c>GetEntityCustomFieldValuesQueryHandler</c>. An exporter that skipped this would be a
/// read-around for every field restriction an admin has configured: the field is hidden in the UI and
/// present in the spreadsheet.
///
/// Restrictions are resolved PER ENTITY TYPE, because <c>ICustomFieldRestrictionResolver</c> keys on
/// the OWNER entity type's permission resource — never on the literal "custom-fields". Resolving once
/// for the whole export would apply one entity type's restrictions to all of them.
///
/// WHY THERE IS NO IDataScopeService CALL HERE, UNLIKE ROW 6.6
/// ----------------------------------------------------------
/// Deliberate, and the contrast is worth stating because the two rows look similar. Row 6.6 reads
/// <c>AuditLog</c> rows, which live in another module's table with no ambient CustomFields tenant
/// filter — so it must resolve an accessible-tenant set explicitly. Definitions are read through the
/// module's own repository, where <c>BaseDbContext</c>'s ambient filter already applies
/// <c>TenantId == null || TenantId == CurrentTenantId</c>, and a drill-down via
/// <c>X-Tenant-Context</c> already moves <c>CurrentTenantId</c>. Layering a second scoping mechanism
/// on top could only either agree with the first (redundant) or disagree with it (a cross-tenant
/// bug), so it is not layered.
///
/// IsExportable IS REPORTED, NEVER USED AS A FILTER
/// ------------------------------------------------
/// It means "values of this field are included in export" — a statement about VALUES. This is a
/// metadata export, so filtering on it would hide the definitions of exactly the fields an admin most
/// wants to audit, and would be curation masquerading as authorization. The column is emitted so the
/// setting is visible; the row is never dropped for it.
/// </summary>
public sealed class ExportCustomFieldDefinitionsQueryHandler
    : IRequestHandler<ExportCustomFieldDefinitionsQuery, Result<ExportResult>>
{
    /// <summary>
    /// Matches <c>ExportAuditLogsQueryHandler.MaxExportRows</c>. An uncapped export is a cheap way to
    /// build an arbitrarily large workbook in memory, and ClosedXML has to hold the whole package
    /// before it can emit a byte.
    /// </summary>
    private const int MaxExportRows = 10_000;

    private const string XlsxContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly ICustomFieldRepository _fields;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICustomFieldRestrictionResolver _restrictions;
    private readonly ICustomFieldDefinitionExportService _exporter;
    private readonly ILocalizer _l;

    public ExportCustomFieldDefinitionsQueryHandler(
        ICustomFieldRepository fields,
        IEntityTypeRegistry entityTypes,
        ICustomFieldRestrictionResolver restrictions,
        ICustomFieldDefinitionExportService exporter,
        ILocalizer localizer
    )
    {
        _fields = fields;
        _entityTypes = entityTypes;
        _restrictions = restrictions;
        _exporter = exporter;
        _l = localizer;
    }

    public async Task<Result<ExportResult>> Handle(
        ExportCustomFieldDefinitionsQuery request,
        CancellationToken ct
    )
    {
        // Validated rather than allowed to return an empty workbook. An unregistered key naturally
        // matches no row, so without this a typo produces a plausible "this entity type has no
        // custom fields" -- the same false-negative shape every other handler in this module guards
        // against.
        if (
            !string.IsNullOrEmpty(request.EntityTypeKey)
            && !_entityTypes.IsRegistered(request.EntityTypeKey)
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]
            );
        }

        // Tenant scoping comes from the ambient filter on this read -- see the type doc for why no
        // second mechanism is layered on. MaxExportRows + 1 so an over-cap export can be REFUSED
        // rather than silently truncated.
        var (definitions, _) = await _fields.GetPagedAsync(
            page: 1,
            pageSize: MaxExportRows + 1,
            search: null,
            entityTypeKey: string.IsNullOrEmpty(request.EntityTypeKey)
                ? null
                : request.EntityTypeKey,
            ct
        );

        if (definitions.Count > MaxExportRows)
        {
            // Refused, not truncated. A spreadsheet that silently stops at row 10,000 reads as a
            // complete answer, and an admin auditing their field configuration would have no way to
            // tell. Naming the cap tells them to narrow by entity type.
            return Error.Validation(
                ErrorCodes.Range,
                _l["customFields.export.tooManyRows", new { max = MaxExportRows }]
            );
        }

        var visible = FilterRestricted(definitions);

        var fileName = string.IsNullOrEmpty(request.EntityTypeKey)
            ? $"custom-field-definitions-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx"
            : $"custom-field-definitions-{Sanitize(request.EntityTypeKey)}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx";

        var bytes = _exporter.BuildWorkbook(visible);

        return Result<ExportResult>.Success(new ExportResult(bytes, XlsxContentType, fileName));
    }

    /// <summary>
    /// Drops definitions whose key the caller may not see.
    ///
    /// <para>
    /// Grouped by entity type so the resolver is called once per type rather than once per row, and
    /// so each type's restrictions are applied only to its own definitions. An entity type that is no
    /// longer registered has no permission resource to resolve against, so its definitions are
    /// OMITTED — deny-by-default. A stale row is not worth a possible disclosure, and the export
    /// would be the only place in the product that showed it.
    /// </para>
    /// </summary>
    private List<CustomField> FilterRestricted(IReadOnlyList<CustomField> definitions)
    {
        var visible = new List<CustomField>(definitions.Count);

        foreach (var group in definitions.GroupBy(d => d.EntityTypeKey, StringComparer.Ordinal))
        {
            var entityType = _entityTypes.Get(group.Key);
            if (entityType is null || string.IsNullOrEmpty(entityType.PermissionResource))
            {
                continue;
            }

            var restricted = _restrictions.GetRestrictedKeys(entityType.PermissionResource);
            visible.AddRange(
                restricted.Count == 0 ? group : group.Where(d => !restricted.Contains(d.Key))
            );
        }

        // Re-sorted after grouping: GroupBy's output order follows first appearance, so without this
        // the workbook's row order would depend on the repository's paging order in a way an admin
        // diffing two exports would see as spurious churn.
        return visible
            .OrderBy(d => d.EntityTypeKey, StringComparer.Ordinal)
            .ThenBy(d => d.SortOrder)
            .ThenBy(d => d.Key, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Strips anything from an entity-type key that has no business in a filename.
    ///
    /// <para>
    /// Entity-type keys are registry-controlled, not user input, so this is belt-and-braces — but a
    /// filename reaches a <c>Content-Disposition</c> header, and a header is the wrong place to find
    /// out that an assumption was wrong.
    /// </para>
    /// </summary>
    private static string Sanitize(string key) =>
        new(key.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.').ToArray());
}
