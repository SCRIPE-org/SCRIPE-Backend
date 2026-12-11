using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.DTOs;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for <see cref="ExportCustomFieldDefinitionsQuery"/> — Wave 6 row 6.4.
/// Delegates rendering/branding to DataTransfer (<see cref="IDocumentGenerationService"/>)
/// after resolving Tier-1 FLS restrictions per owner entity type.
/// </summary>
public sealed class ExportCustomFieldDefinitionsQueryHandler
    : IRequestHandler<ExportCustomFieldDefinitionsQuery, Result<ExportResult>>,
        ICustomFieldDefinitionsReportDatasetBuilder
{
    private const int MaxExportRows = 10_000;

    private readonly ICustomFieldRepository _fields;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICustomFieldRestrictionResolver _restrictions;
    private readonly IDocumentGenerationService _documentGeneration;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;

    public ExportCustomFieldDefinitionsQueryHandler(
        ICustomFieldRepository fields,
        IEntityTypeRegistry entityTypes,
        ICustomFieldRestrictionResolver restrictions,
        IDocumentGenerationService documentGeneration,
        ILocalizer localizer,
        ICurrentUser? currentUser = null
    )
    {
        _fields = fields;
        _entityTypes = entityTypes;
        _restrictions = restrictions;
        _documentGeneration = documentGeneration;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<ExportResult>> Handle(
        ExportCustomFieldDefinitionsQuery request,
        CancellationToken ct
    )
    {
        var modelResult = await BuildDefinitionsDatasetAsync(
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
        var fileName = string.IsNullOrEmpty(request.EntityTypeKey)
            ? $"custom-field-definitions-{DateTime.UtcNow:yyyyMMdd-HHmmss}.{ext}"
            : $"custom-field-definitions-{Sanitize(request.EntityTypeKey)}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.{ext}";

        var tenantId = _currentUser?.EffectiveTenantId ?? _currentUser?.TenantId ?? Guid.Empty;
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

    public async Task<Result<ReportDocumentModel>> BuildDefinitionsDatasetAsync(
        string? entityTypeKey,
        string locale,
        CoreDocumentFormat format,
        CancellationToken ct = default
    )
    {
        if (!string.IsNullOrEmpty(entityTypeKey) && !_entityTypes.IsRegistered(entityTypeKey))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = entityTypeKey }]
            );
        }

        var (definitions, _) = await _fields.GetPagedAsync(
            page: 1,
            pageSize: MaxExportRows + 1,
            search: null,
            entityTypeKey: string.IsNullOrEmpty(entityTypeKey) ? null : entityTypeKey,
            ct
        );

        if (definitions.Count > MaxExportRows)
        {
            return Error.Validation(
                ErrorCodes.Range,
                _l["customFields.export.tooManyRows", new { max = MaxExportRows }]
            );
        }

        var visible = FilterRestricted(definitions);
        var actorDisplay = !string.IsNullOrWhiteSpace(_currentUser?.Username)
            ? _currentUser!.Username
            : _currentUser?.GetClaim("email");

        return Result.Success(
            CustomFieldsReportModelBuilder.BuildDefinitionsModel(
                visible,
                entityTypeKey,
                locale,
                actorDisplay,
                format
            )
        );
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
