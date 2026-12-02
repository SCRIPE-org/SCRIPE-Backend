using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Services;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Handler for ExportDashboardOverviewQuery — overview KPIs + recent changes export.
/// Reuses AuditExportData/IExportService to generate CSV/Excel/PDF.
/// </summary>
public sealed class ExportDashboardOverviewQueryHandler
    : IRequestHandler<ExportDashboardOverviewQuery, Result<ExportResult>>
{
    private readonly IAuditLogRepository _repo;
    private readonly IDataScopeService _dataScopeService;
    private readonly IExportService _exportService;
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;
    private const int MaxRows = 10_000;

    /// <summary>
    /// Initializes a new instance of <see cref="ExportDashboardOverviewQueryHandler"/>.
    /// </summary>
    /// <param name="repo">Repository for querying user group entities.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="exportService">Service for rendering exported datasets into CSV, Excel, or PDF files.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="restrictedFieldsResolver">Optional field-level security restricted fields resolver.</param>
    public ExportDashboardOverviewQueryHandler(
        IAuditLogRepository repo,
        IDataScopeService dataScopeService,
        IExportService exportService,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repo = repo;
        _dataScopeService = dataScopeService;
        _exportService = exportService;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    /// <summary>
    /// Handles <see cref="ExportDashboardOverviewQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<ExportResult>> Handle(
        ExportDashboardOverviewQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsAuthenticated)
            return Result.Failure<ExportResult>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );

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

        var format = (request.Format ?? "csv").ToLowerInvariant();
        if (format is not ("csv" or "excel" or "pdf"))
            return Result.Failure<ExportResult>(
                Error.Validation("Export.InvalidFormat", "Format must be 'csv', 'excel', or 'pdf'.")
            );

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

        IReadOnlyList<AuditLog> items;
        int totalCount;
        if (tenantIds is { Count: 0 })
        {
            items = [];
            totalCount = 0;
        }
        else
        {
            var filter = new AuditLogFilter
            {
                TenantIds = tenantIds,
                DateFrom = request.DateFrom,
                DateTo = request.DateTo,
            };

            var result = await _repo.GetPagedAsync(filter, 1, MaxRows, ct);
            items = result.Items;
            totalCount = result.TotalCount;
        }

        var exportData = BuildExportData(items, totalCount, request, "Overview Report");
        var restrictedFields = await AuditExportRedactionHelper.ResolveRestrictedFieldsAsync(
            _restrictedFieldsResolver,
            _currentUser,
            ct,
            "audit",
            "dashboard"
        );
        exportData = AuditExportRedactionHelper.Scrub(exportData, restrictedFields);
        return await GenerateExport(exportData, format, "overview-report", ct);
    }

    private AuditExportData BuildExportData(
        IReadOnlyList<AuditLog> items,
        int totalCount,
        ExportDashboardOverviewQuery request,
        string label
    )
    {
        var rows = items
            .Select(a => new AuditExportRow(
                a.Id,
                a.EventType,
                a.HttpMethod,
                a.Endpoint,
                a.EntityType,
                a.EntityId,
                a.Username,
                a.IsAdmin,
                a.IpAddress,
                a.IsSuccess,
                a.ErrorMessage,
                a.Timestamp,
                a.TenantId
            ))
            .ToList();

        var successCount = items.Count(a => a.IsSuccess);
        var failureCount = items.Count(a => !a.IsSuccess);
        var uniqueUsers = items
            .Where(a => a.Username != null)
            .Select(a => a.Username)
            .Distinct()
            .Count();
        var uniqueIPs = items
            .Where(a => a.IpAddress != null)
            .Select(a => a.IpAddress)
            .Distinct()
            .Count();

        var eventDistribution = items
            .GroupBy(a => a.EventType)
            .Select(g => new EventTypeDistribution(
                g.Key,
                g.Count(),
                items.Count > 0 ? Math.Round(g.Count() * 100.0 / items.Count, 1) : 0
            ))
            .OrderByDescending(e => e.Count)
            .ToList();

        var dailyActivity = items
            .GroupBy(a => a.Timestamp.Date)
            .Select(g => new DailyActivityPoint(
                g.Key,
                g.Count(),
                g.Count(a => a.IsSuccess),
                g.Count(a => !a.IsSuccess)
            ))
            .OrderBy(d => d.Date)
            .ToList();

        var topUsers = items
            .Where(a => !string.IsNullOrEmpty(a.Username))
            .GroupBy(a => a.Username!)
            .Select(g => new TopUserEntry(g.Key, g.Count(), g.Count(a => !a.IsSuccess)))
            .OrderByDescending(u => u.EventCount)
            .Take(10)
            .ToList();

        var topIPs = items
            .Where(a => !string.IsNullOrEmpty(a.IpAddress))
            .GroupBy(a => a.IpAddress!)
            .Select(g => new TopIPEntry(
                g.Key,
                g.Count(),
                g.Count(a => !a.IsSuccess),
                g.OrderByDescending(a => a.Timestamp).FirstOrDefault()?.Username
            ))
            .OrderByDescending(ip => ip.EventCount)
            .Take(10)
            .ToList();

        var peakHour =
            items.Count > 0
                ? items
                    .GroupBy(a => a.Timestamp.Hour)
                    .OrderByDescending(g => g.Count())
                    .First()
                    .Key.ToString("00") + ":00"
                : null;

        return new AuditExportData
        {
            FilterDateFrom = request.DateFrom,
            FilterDateTo = request.DateTo,
            GeneratedAt = DateTime.UtcNow,
            GeneratedBy = _currentUser.Username,
            Rows = rows,
            TotalEvents = totalCount,
            SuccessCount = successCount,
            FailureCount = failureCount,
            UniqueUsers = uniqueUsers,
            UniqueIPs = uniqueIPs,
            TopEventType = eventDistribution.FirstOrDefault()?.EventType,
            PeakHour = peakHour,
            EventDistribution = eventDistribution,
            DailyActivity = dailyActivity,
            TopUsers = topUsers,
            TopIPs = topIPs,
        };
    }

    private async Task<ExportResult> GenerateExport(
        AuditExportData data,
        string format,
        string filePrefix,
        CancellationToken ct
    )
    {
        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        return format switch
        {
            "excel" => new ExportResult(
                await _exportService.GenerateOverviewExcelAsync(data, ct),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"{filePrefix}-{timestamp}.xlsx"
            ),
            "pdf" => new ExportResult(
                await _exportService.GenerateOverviewPdfAsync(data, ct),
                "application/pdf",
                $"{filePrefix}-{timestamp}.pdf"
            ),
            _ => new ExportResult(
                await _exportService.GenerateCsvAsync(data, ct),
                "text/csv",
                $"{filePrefix}-{timestamp}.csv"
            ),
        };
    }
}
