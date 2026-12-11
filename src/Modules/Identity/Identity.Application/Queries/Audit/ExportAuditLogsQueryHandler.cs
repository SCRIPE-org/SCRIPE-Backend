using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.DTOs;
using Core.Application.Localization;
using Identity.Application.Services;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Identity.Application.Queries.Audit;

/// <summary>
/// Handler for ExportAuditLogsQuery — aggregates bounded audit telemetry and generates
/// multi-format exports via <see cref="IDocumentGenerationService"/>.
/// </summary>
public sealed class ExportAuditLogsQueryHandler
    : IRequestHandler<ExportAuditLogsQuery, Result<ExportResult>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IDocumentGenerationService _documentGenerationService;
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="ExportAuditLogsQueryHandler"/>.
    /// </summary>
    public ExportAuditLogsQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        IDocumentGenerationService documentGenerationService,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _documentGenerationService = documentGenerationService;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    /// <summary>
    /// Handles <see cref="ExportAuditLogsQuery"/> and returns the generated export file.
    /// </summary>
    public async Task<Result<ExportResult>> Handle(
        ExportAuditLogsQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsAuthenticated)
        {
            return Result.Failure<ExportResult>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );
        }

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("audit.export"))
        {
            return Result.Failure<ExportResult>(
                Error.Forbidden(ErrorCodes.Forbidden, "Missing required permission: audit.export.")
            );
        }

        var format = (request.Format ?? "csv").Trim().ToLowerInvariant();
        if (format is not ("csv" or "excel" or "xlsx" or "pdf"))
        {
            return Result.Failure<ExportResult>(
                Error.Validation("Export.InvalidFormat", "Format must be 'csv', 'excel', or 'pdf'.")
            );
        }

        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.export", ct);

        var exportData = await AuditExportDataBuilder.BuildAsync(
            _auditLogRepository,
            tenantIds,
            AuditReportModelBuilder.AuditReportScope.Audit,
            _currentUser,
            _restrictedFieldsResolver,
            eventType: request.EventType,
            username: request.Username,
            entityType: request.EntityType,
            search: request.Search,
            correlationId: request.CorrelationId,
            dateFrom: request.DateFrom,
            dateTo: request.DateTo,
            isSuccess: request.IsSuccess,
            maxRows: AuditExportDataBuilder.MaxExportRows,
            ct: ct
        );

        var (docFormat, contentType, filePrefix, ext) = format switch
        {
            "excel" or "xlsx" => (
                CoreDocumentFormat.Xlsx,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "audit-report",
                "xlsx"
            ),
            "pdf" => (CoreDocumentFormat.Pdf, "application/pdf", "audit-report", "pdf"),
            _ => (CoreDocumentFormat.Csv, "text/csv", "audit-logs", "csv"),
        };

        var locale = ResolveLocale(_currentUser);
        var model = AuditReportModelBuilder.Build(
            exportData,
            AuditReportModelBuilder.AuditReportScope.Audit,
            locale,
            forTabularExport: docFormat == CoreDocumentFormat.Csv
        );

        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var effectiveTenantId = tenantIds is { Count: 1 }
            ? tenantIds[0]
            : (_currentUser.EffectiveTenantId ?? Guid.Empty);
        var generated = await _documentGenerationService.GenerateReportDocumentAsync(
            new ReportDocumentRequest(
                TenantId: effectiveTenantId,
                Locale: locale,
                Model: model,
                Format: docFormat,
                FileNameOverride: $"{filePrefix}-{timestamp}.{ext}",
                PreferTenantBranding: effectiveTenantId != Guid.Empty
            ),
            ct
        );

        if (generated.IsFailure)
        {
            return Result.Failure<ExportResult>(generated.Error);
        }

        return new ExportResult(generated.Value.Content, contentType, generated.Value.FileName);
    }

    private static string ResolveLocale(ICurrentUser currentUser) =>
        !string.IsNullOrWhiteSpace(currentUser.Language)
        && currentUser.Language.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase)
            ? "ar"
            : "en";
}
