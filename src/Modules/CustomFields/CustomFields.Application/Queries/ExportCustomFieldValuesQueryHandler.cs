using System.Globalization;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for <see cref="ExportCustomFieldValuesQuery"/> — Wave 6 row 6.4's completion.
///
/// FOUR GATES, IN COST ORDER
/// --------------------------
/// <list type="number">
/// <item><b>Registered?</b> Same as every other handler in this module — an unregistered key has no
/// permission resource to check against.</item>
/// <item><b>Permitted?</b> <c>{PermissionResource}.view</c> — the IDENTICAL string
/// <see cref="GetEntityCustomFieldValuesQueryHandler"/> and
/// <see cref="GetBulkEntityCustomFieldValuesQueryHandler"/> check, never
/// <c>custom-fields.export</c> (the definitions export's OWN admin-scoped permission). Values belong
/// to the owner entity type's data, not to Custom Fields' own configuration surface, and there is no
/// elevated "bulk view" permission anywhere else in this module — the bulk table-columns read already
/// serves up to 100 owners under this same single permission. Inventing one here for the export alone
/// would be a new rule, not a mirrored one.</item>
/// <item><b>Which records may be named — SCOPED, via <c>IEntityLookupRegistry</c>.</b> See the type's
/// own doc comment. Every owner id this handler ever sees came from a page <c>SearchAsync</c> already
/// scoped, tenant-filtered and soft-delete-filtered — never from anything the caller supplied.</item>
/// <item><b>Which FIELDS may be named — <c>ICustomFieldRestrictionResolver</c>,</b> the same Tier-1
/// gate <see cref="GetEntityCustomFieldValuesQueryHandler"/> applies to a single owner's read. THE
/// SECURITY-CRITICAL LINE: a restricted field's value must never appear in an export the same caller
/// could not read directly. <c>ExportCustomFieldValuesQueryHandlerTests</c> proves this by mutation —
/// deleting the filter turns the security test red.</item>
/// </list>
///
/// WHY THE CUTOVER BRANCH IS REPLICATED HERE TOO
/// ----------------------------------------------
/// <c>CustomFieldValue</c> (legacy) and <c>EntityFieldValue</c> (Wave 1's dual-write target) can each
/// be the live source for a given tenant/entity-type pair depending on the per-tenant cutover flag.
/// Reading only the legacy table would silently export STALE or EMPTY data for any tenant that has
/// already cut over — a correctness bug, not a style choice — so this resolves <c>useCutover</c> once
/// per export exactly as <see cref="GetBulkEntityCustomFieldValuesQueryHandler"/> does once per
/// request, not once per owner.
///
/// WHY VISIBILITY RULES (WAVE 5 ROW 5.3) ARE DELIBERATELY NOT APPLIED
/// --------------------------------------------------------------------
/// A <c>Context</c> visibility rule hides a field from a FORM when a sibling field's value makes it
/// momentarily irrelevant — a rendering decision, not an authorization one. Its operand is already
/// gated by Tier-1 (ruling R7: a rule whose operand the caller cannot read is refused at configuration
/// time), so the rule itself guards nothing an export needs to re-check. Applying it here would mean a
/// value that IS stored, and that the caller IS permitted to see, silently disappearing from an audit
/// export because of the state of an unrelated field on that one record — exactly the kind of
/// curation-as-authorization the definitions export's own doc comment refuses for <c>IsExportable</c>.
///
/// LONG FORMAT, ROW CAP
/// ---------------------
/// One row per (owner record, field). <see cref="MaxExportRows"/> bounds the total CELL COUNT
/// (owners × visible fields), not the owner count alone, matching
/// <see cref="ExportCustomFieldDefinitionsQueryHandler.MaxExportRows"/>'s value (10,000) but not its
/// unit — a values export can hit the cap with far fewer owners once a record type carries many
/// fields. Refused, never truncated, for the identical reason: a spreadsheet that silently stops reads
/// as a complete answer.
/// </summary>
public sealed class ExportCustomFieldValuesQueryHandler
    : IRequestHandler<ExportCustomFieldValuesQuery, Result<ExportResult>>
{
    /// <summary>
    /// Caps total (owner × visible field) rows in the workbook — see the type doc for why this is a
    /// cell-count cap, not an owner-count cap.
    /// </summary>
    private const int MaxExportRows = 10_000;

    private const string XlsxContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly ICustomFieldRepository _definitions;
    private readonly ICustomFieldValueRepository _values;
    private readonly IEntityFieldValueRepository _entityFieldValues;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityLookupRegistry _lookup;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;
    private readonly IOptions<CustomFieldsCutoverOptions> _cutoverOptions;
    private readonly IEnumerable<IModuleFeatureProvider> _featureProviders;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly ICustomFieldRestrictionResolver _restrictions;
    private readonly ICustomFieldValueExportService _exporter;

    public ExportCustomFieldValuesQueryHandler(
        ICustomFieldRepository definitions,
        ICustomFieldValueRepository values,
        IEntityFieldValueRepository entityFieldValues,
        IEntityTypeRegistry entityTypes,
        IEntityLookupRegistry lookup,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IFeatureChecker featureChecker,
        IOptions<CustomFieldsCutoverOptions> cutoverOptions,
        IEnumerable<IModuleFeatureProvider> featureProviders,
        IValueTypeHandlerRegistry registry,
        ICustomFieldRestrictionResolver restrictions,
        ICustomFieldValueExportService exporter)
    {
        _definitions = definitions;
        _values = values;
        _entityFieldValues = entityFieldValues;
        _entityTypes = entityTypes;
        _lookup = lookup;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
        _featureChecker = featureChecker;
        _cutoverOptions = cutoverOptions;
        _featureProviders = featureProviders;
        _registry = registry;
        _restrictions = restrictions;
        _exporter = exporter;
    }

    /// <summary>
    /// Same code-level allow-list guard as <see cref="GetEntityCustomFieldValuesQueryHandler"/>'s own
    /// copy — see that handler's doc comment for why this can never fail open regardless of which
    /// <see cref="IFeatureChecker"/> implementation is composed into this host.
    /// </summary>
    private bool IsEntityTypeRegisteredForCutover(string entityTypeKey) =>
        _featureProviders
            .SelectMany(p => p.GetFeatures())
            .Any(f => f.Key == CustomFieldsCutoverFlags.FlagNameFor(entityTypeKey));

    public async Task<Result<ExportResult>> Handle(
        ExportCustomFieldValuesQuery request, CancellationToken ct)
    {
        var entityType = _entityTypes.Get(request.EntityTypeKey);
        if (entityType is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]);
        }

        if (!_currentUser.HasPermission($"{entityType.PermissionResource}.view"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenView"]);
        }

        var allDefinitions = await _definitions.GetActiveByEntityTypeAsync(entityType.Key, ct);

        // Tier-1 field-level security -- THE security-critical line. See the type doc's gate 4.
        var restrictedKeys = _restrictions.GetRestrictedKeys(entityType.PermissionResource);
        var definitions = (restrictedKeys.Count == 0
                ? allDefinitions
                : allDefinitions.Where(d => !restrictedKeys.Contains(d.Key)))
            .OrderBy(d => d.SortOrder)
            .ThenBy(d => d.Key, StringComparer.Ordinal)
            .ToList();

        var fileName =
            $"custom-field-values-{Sanitize(entityType.Key)}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx";

        if (definitions.Count == 0)
        {
            // No visible fields -- nothing any owner record could show, so there is no reason to pay
            // for the lookup-registry round trip. Same short-circuit reasoning as
            // GetBulkEntityCustomFieldValuesQueryHandler's "no columns" branch.
            return new ExportResult(_exporter.BuildWorkbook([]), XlsxContentType, fileName);
        }

        // ── Which records may be named: scoped via IEntityLookupRegistry, page by page ──
        //
        // Every owner id below came from a page this caller could already browse in a picker for this
        // same entity type -- registered, permitted, scope-resolved, tenant- and soft-delete-filtered,
        // and re-checked row by row. See the query's own doc comment for why this is the SAME machinery
        // Wave 4/4.2 already uses, not a second rule.
        var ownerItems = new List<EntityLookupItem>();
        var page = 1;
        while (true)
        {
            var pageResult = await _lookup.SearchAsync(
                new EntityLookupRequest(entityType.Key, null, page, PagedResult<EntityLookupItem>.MaxPageSize),
                ct);

            if (pageResult.IsFailure)
            {
                // Propagated as-is: Forbidden (scope cannot be expressed, e.g. "own"), UnknownEntityType,
                // or ModuleDependencyUnavailable (no live provider in this deployment) are all real,
                // distinct answers the registry already produced -- re-wrapping them here would only
                // lose information.
                return pageResult.Error;
            }

            var batch = pageResult.Value.Items;
            if (batch.Count == 0)
            {
                break;
            }

            ownerItems.AddRange(batch);

            // Refused, not truncated -- checked incrementally so a caller with an enormous accessible
            // set is stopped as soon as the cap is crossed, not after every page has been fetched.
            if ((long)ownerItems.Count * definitions.Count > MaxExportRows)
            {
                return Error.Validation(
                    ErrorCodes.Range,
                    _l["customFields.export.tooManyValueRows", new { max = MaxExportRows }]);
            }

            if (!pageResult.Value.HasNextPage)
            {
                break;
            }

            page++;
        }

        // ── Value source: dual-write cutover, resolved ONCE for the whole export ──
        Dictionary<Guid, Dictionary<Guid, CustomFieldValue>> valuesByOwner = new();
        Dictionary<Guid, Dictionary<Guid, EntityFieldValue>> entityValuesByOwner = new();

        var useCutover = false;
        if (ownerItems.Count > 0)
        {
            var ownerIds = ownerItems.Select(o => o.Id).ToList();

            useCutover = _cutoverOptions.Value.Enabled
                && IsEntityTypeRegisteredForCutover(entityType.Key)
                && _currentUser.TenantId is { } tid
                && await _featureChecker.IsEnabledAsync(
                    tid, CustomFieldsCutoverFlags.FlagNameFor(entityType.Key), ct);

            if (useCutover)
            {
                entityValuesByOwner = (await _entityFieldValues.GetByOwnersAsync(entityType.Key, ownerIds, ct))
                    .GroupBy(v => v.OwnerEntityId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.GroupBy(v => v.FieldDefinitionId)
                            .ToDictionary(fg => fg.Key, fg => fg.OrderByDescending(v => v.TenantId.HasValue).First()));
            }
            else
            {
                valuesByOwner = (await _values.GetByOwnersAsync(entityType.Key, ownerIds, ct))
                    .GroupBy(v => v.OwnerEntityId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.GroupBy(v => v.CustomFieldId)
                            .ToDictionary(fg => fg.Key, fg => fg.OrderByDescending(v => v.TenantId.HasValue).First()));
            }
        }

        var exportRows = new List<CustomFieldValueExportRow>(ownerItems.Count * definitions.Count);
        foreach (var owner in ownerItems)
        {
            if (useCutover)
            {
                var fieldMap = entityValuesByOwner.GetValueOrDefault(owner.Id)
                    ?? new Dictionary<Guid, EntityFieldValue>();
                foreach (var definition in definitions)
                {
                    var scalar = ProjectScalar(definition, fieldMap.GetValueOrDefault(definition.Id));
                    exportRows.Add(BuildRow(entityType.Key, owner, definition, scalar));
                }
            }
            else
            {
                var fieldMap = valuesByOwner.GetValueOrDefault(owner.Id)
                    ?? new Dictionary<Guid, CustomFieldValue>();
                foreach (var definition in definitions)
                {
                    var scalar = ProjectScalar(definition, fieldMap.GetValueOrDefault(definition.Id));
                    exportRows.Add(BuildRow(entityType.Key, owner, definition, scalar));
                }
            }
        }

        var bytes = _exporter.BuildWorkbook(exportRows);

        return new ExportResult(bytes, XlsxContentType, fileName);
    }

    private CustomFieldValueExportRow BuildRow(
        string entityTypeKey, EntityLookupItem owner, CustomField definition, object? scalar) =>
        new(
            entityTypeKey,
            owner.DisplayName,
            _idEncryption.Encrypt(owner.Id),
            definition.Key,
            _idEncryption.Encrypt(definition.Id),
            definition.LabelEn,
            definition.LabelAr,
            definition.ValueType.ToString(),
            definition.Sensitivity.ToString(),
            FormatValue(scalar));

    // TryGet (not Get): one corrupt/out-of-range persisted ValueType must not sink the whole export --
    // same reasoning as the sibling read handlers' identical pair of overloads.
    private object? ProjectScalar(CustomField definition, CustomFieldValue? value) =>
        value is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null
            ? handler.Project(value.ToReader())
            : null;

    private object? ProjectScalar(CustomField definition, EntityFieldValue? value) =>
        value is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null
            ? handler.Project(value.ToReader())
            : null;

    /// <summary>
    /// Renders a projected scalar as plain display text, never a typed value -- see
    /// <see cref="ICustomFieldValueExportService"/> for why the writer must never see anything but
    /// strings.
    ///
    /// <para>
    /// Most of the 22 value types project to a plain scalar (<c>string</c>/<c>bool</c>/<c>decimal</c>/
    /// date) and are handled by name. The handful that project to a small record
    /// (<c>EntityReferenceProjection</c> for Reference/File/Image/UserReference, <c>CurrencyValue</c>,
    /// <c>DateTimeZoneValue</c>, <c>RichTextProjection</c>) fall through to the JSON fallback: safe
    /// (JSON text can never begin with a formula-triggering character after ClosedXML's own escaping,
    /// and the cell is written through <c>SetText</c> regardless of its first character), inspectable,
    /// and never throws -- which matters here specifically because one bad value must not sink an
    /// export of thousands of unrelated rows.
    /// </para>
    /// </summary>
    private static string FormatValue(object? scalar) => scalar switch
    {
        null => string.Empty,
        string s => s,
        bool b => b ? "Yes" : "No",
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime dt => dt.ToString("u", CultureInfo.InvariantCulture),
        TimeOnly t => t.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        IEnumerable<string> many => string.Join("\n", many),
        _ => JsonSerializer.Serialize(scalar, scalar.GetType()),
    };

    /// <summary>
    /// Same belt-and-braces filename guard as
    /// <see cref="ExportCustomFieldDefinitionsQueryHandler"/>'s own copy -- entity-type keys are
    /// registry-controlled, not user input, but a filename reaches a <c>Content-Disposition</c> header.
    /// </summary>
    private static string Sanitize(string key) =>
        new(key.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.').ToArray());
}
