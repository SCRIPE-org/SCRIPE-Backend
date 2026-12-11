using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.DTOs;
using Core.Application.Localization;
using Identity.Application.Services;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Handler for ExportDashboardAnalyticsQuery — login activity, event distribution, and user analytics
/// rendered via <see cref="IDocumentGenerationService"/>.
/// </summary>
public sealed class ExportDashboardAnalyticsQueryHandler
    : IRequestHandler<ExportDashboardAnalyticsQuery, Result<ExportResult>>
{
    private readonly IAuditLogRepository _repo;
    private readonly IDataScopeService _dataScopeService;
    private readonly IDocumentGenerationService _documentGenerationService;
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="ExportDashboardAnalyticsQueryHandler"/>.
    /// </summary>
    public ExportDashboardAnalyticsQueryHandler(
        IAuditLogRepository repo,
        IDataScopeService dataScopeService,
        IDocumentGenerationService documentGenerationService,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repo = repo;
        _dataScopeService = dataScopeService;
        _documentGenerationService = documentGenerationService;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    /// <summary>
    /// Handles <see cref="ExportDashboardAnalyticsQuery"/> and returns the generated export file.
    /// </summary>
    public async Task<Result<ExportResult>> Handle(
        ExportDashboardAnalyticsQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsAuthenticated)
        {
            return Result.Failure<ExportResult>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && (
                !_currentUser.HasPermission("dashboard.view")
                || !_currentUser.HasPermission("audit.export")
            )
        )
        {
            return Result.Failure<ExportResult>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permissions: dashboard.view and audit.export."
                )
            );
        }

        var format = (request.Format ?? "csv").Trim().ToLowerInvariant();
        if (format is not ("csv" or "excel" or "xlsx" or "pdf"))
        {
            return Result.Failure<ExportResult>(
                Error.Validation("Export.InvalidFormat", "Format must be 'csv', 'excel', or 'pdf'.")
            );
        }

        var dashTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "dashboard.view",
            ct
        );
        var auditTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "audit.export",
            ct
        );
        var tenantIds = AuditExportRedactionHelper.IntersectTenantScopes(
            dashTenantIds,
            auditTenantIds
        );

        var exportData = await AuditExportDataBuilder.BuildAsync(
            _repo,
            tenantIds,
            AuditReportModelBuilder.AuditReportScope.Analytics,
            _currentUser,
            _restrictedFieldsResolver,
            dateFrom: request.DateFrom,
            dateTo: request.DateTo,
            maxRows: AuditExportDataBuilder.MaxExportRows,
            ct: ct
        );

        var (docFormat, contentType, ext) = format switch
        {
            "excel" or "xlsx" => (
                CoreDocumentFormat.Xlsx,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "xlsx"
            ),
            "pdf" => (CoreDocumentFormat.Pdf, "application/pdf", "pdf"),
            _ => (CoreDocumentFormat.Csv, "text/csv", "csv"),
        };

        var locale =
            !string.IsNullOrWhiteSpace(_currentUser.Language)
            && _currentUser.Language.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase)
                ? "ar"
                : "en";

        var model = AuditReportModelBuilder.Build(
            exportData,
            AuditReportModelBuilder.AuditReportScope.Analytics,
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
                FileNameOverride: $"analytics-report-{timestamp}.{ext}",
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
}
