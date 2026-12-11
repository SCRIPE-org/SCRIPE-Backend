using System.Globalization;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.DTOs;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Options;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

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
public sealed partial class ExportCustomFieldValuesQueryHandler
    : IRequestHandler<ExportCustomFieldValuesQuery, Result<ExportResult>>,
        ICustomFieldValuesReportDatasetBuilder
{
    /// <summary>
    /// Caps total (owner × visible field) rows in the workbook — see the type doc for why this is a
    /// cell-count cap, not an owner-count cap.
    /// </summary>
    private const int MaxExportRows = 10_000;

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
    private readonly IDocumentGenerationService _documentGeneration;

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
        IDocumentGenerationService documentGeneration
    )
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
        _documentGeneration = documentGeneration;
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
        ExportCustomFieldValuesQuery request,
        CancellationToken ct
    )
    {
        var modelResult = await BuildValuesDatasetAsync(
            request.EntityTypeKey,
            request.Locale,
            request.Format,
            ct
        );
        if (modelResult.IsFailure)
            return modelResult.Error;

        var ext = request.Format switch
        {
            CoreDocumentFormat.Pdf => "pdf",
            CoreDocumentFormat.Csv => "csv",
            _ => "xlsx",
        };
        var fileName =
            $"custom-field-values-{Sanitize(request.EntityTypeKey)}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.{ext}";

        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId ?? Guid.Empty;
        var rendered = await _documentGeneration.GenerateReportDocumentAsync(
            new ReportDocumentRequest(
                TenantId: tenantId,
                Locale: request.Locale,
                Model: modelResult.Value,
                Format: request.Format,
                FileNameOverride: fileName,
                PreferTenantBranding: true
            ),
            ct
        );
        if (rendered.IsFailure)
            return rendered.Error;

        return Result<ExportResult>.Success(
            new ExportResult(
                rendered.Value.Content,
                rendered.Value.ContentType,
                rendered.Value.FileName
            )
        );
    }

    public async Task<Result<ReportDocumentModel>> BuildValuesDatasetAsync(
        string entityTypeKey,
        string locale,
        CoreDocumentFormat format,
        CancellationToken ct = default
    )
    {
        var entityType = _entityTypes.Get(entityTypeKey);
        if (entityType is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = entityTypeKey }]
            );
        }

        if (!_currentUser.HasPermission($"{entityType.PermissionResource}.view"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenView"]);
        }

        var allDefinitions = await _definitions.GetActiveByEntityTypeAsync(entityType.Key, ct);

        // Tier-1 field-level security -- THE security-critical line. See the type doc's gate 4.
        var restrictedKeys = _restrictions.GetRestrictedKeys(entityType.PermissionResource);
        var canViewSensitive =
            _currentUser.IsSystemProtectedAdmin
            || _currentUser.HasPermission("custom-fields.view-sensitive");
        var definitions = (
            restrictedKeys.Count == 0
                ? allDefinitions
                : allDefinitions.Where(d => !restrictedKeys.Contains(d.Key))
        )
            .Where(d => canViewSensitive || d.Sensitivity < FieldSensitivity.Confidential)
            .OrderBy(d => d.SortOrder)
            .ThenBy(d => d.Key, StringComparer.Ordinal)
            .ToList();

        var actorDisplay = !string.IsNullOrWhiteSpace(_currentUser.Username)
            ? _currentUser.Username
            : _currentUser.GetClaim("email");

        if (definitions.Count == 0)
        {
            return Result.Success(
                CustomFieldsReportModelBuilder.BuildValuesModel(
                    [],
                    entityType.Key,
                    locale,
                    actorDisplay,
                    format
                )
            );
        }

        var ownerItems = new List<EntityLookupItem>();
        var page = 1;
        while (true)
        {
            var pageResult = await _lookup.SearchAsync(
                new EntityLookupRequest(
                    entityType.Key,
                    null,
                    page,
                    PagedResult<EntityLookupItem>.MaxPageSize
                ),
                ct
            );

            if (pageResult.IsFailure)
                return pageResult.Error;

            var batch = pageResult.Value.Items;
            if (batch.Count == 0)
                break;

            ownerItems.AddRange(batch);

            if ((long)ownerItems.Count * definitions.Count > MaxExportRows)
            {
                return Error.Validation(
                    ErrorCodes.Range,
                    _l["customFields.export.tooManyValueRows", new { max = MaxExportRows }]
                );
            }

            if (!pageResult.Value.HasNextPage)
                break;

            page++;
        }

        Dictionary<Guid, Dictionary<Guid, CustomFieldValue>> valuesByOwner = new();
        Dictionary<Guid, Dictionary<Guid, EntityFieldValue>> entityValuesByOwner = new();

        var useCutover = false;
        if (ownerItems.Count > 0)
        {
            var ownerIds = ownerItems.Select(o => o.Id).ToList();

            useCutover =
                _cutoverOptions.Value.Enabled
                && IsEntityTypeRegisteredForCutover(entityType.Key)
                && _currentUser.TenantId is { } tid
                && await _featureChecker.IsEnabledAsync(
                    tid,
                    CustomFieldsCutoverFlags.FlagNameFor(entityType.Key),
                    ct
                );

            if (useCutover)
            {
                entityValuesByOwner = (
                    await _entityFieldValues.GetByOwnersAsync(entityType.Key, ownerIds, ct)
                )
                    .GroupBy(v => v.OwnerEntityId)
                    .ToDictionary(
                        g => g.Key,
                        g =>
                            g.GroupBy(v => v.FieldDefinitionId)
                                .ToDictionary(
                                    fg => fg.Key,
                                    fg => fg.OrderByDescending(v => v.TenantId.HasValue).First()
                                )
                    );
            }
            else
            {
                valuesByOwner = (await _values.GetByOwnersAsync(entityType.Key, ownerIds, ct))
                    .GroupBy(v => v.OwnerEntityId)
                    .ToDictionary(
                        g => g.Key,
                        g =>
                            g.GroupBy(v => v.CustomFieldId)
                                .ToDictionary(
                                    fg => fg.Key,
                                    fg => fg.OrderByDescending(v => v.TenantId.HasValue).First()
                                )
                    );
            }
        }

        var exportRows = BuildExportRows(
            entityType.Key,
            ownerItems,
            definitions,
            useCutover,
            entityValuesByOwner,
            valuesByOwner
        );

        return Result.Success(
            CustomFieldsReportModelBuilder.BuildValuesModel(
                exportRows,
                entityType.Key,
                locale,
                actorDisplay,
                format
            )
        );
    }
}
