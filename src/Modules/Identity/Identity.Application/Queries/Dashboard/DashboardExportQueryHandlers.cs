using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Handler for ExportDashboardOverviewQuery — overview KPIs + recent changes export.
/// Reuses AuditExportData/IExportService to generate CSV/Excel/PDF.
/// </summary>
public sealed class ExportDashboardOverviewQueryHandler
    : IQueryHandler<ExportDashboardOverviewQuery, ExportResult>
{
    private readonly IAuditLogRepository _repo;
    private readonly IDataScopeService _dataScopeService;
    private readonly IExportService _exportService;
    private readonly ICurrentUser _currentUser;
    private const int MaxRows = 10_000;

    public ExportDashboardOverviewQueryHandler(
        IAuditLogRepository repo,
        IDataScopeService dataScopeService,
        IExportService exportService,
        ICurrentUser currentUser
    )
    {
        _repo = repo;
        _dataScopeService = dataScopeService;
        _exportService = exportService;
        _currentUser = currentUser;
    }

    public async Task<Result<ExportResult>> Handle(
        ExportDashboardOverviewQuery request,
        CancellationToken ct
    )
    {
        var format = (request.Format ?? "csv").ToLowerInvariant();
        if (format is not ("csv" or "excel" or "pdf"))
            return Result.Failure<ExportResult>(
                new Error("Export.InvalidFormat", "Format must be 'csv', 'excel', or 'pdf'.")
            );

        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("dashboard.view", ct);

        var filter = new AuditLogFilter
        {
            TenantIds = tenantIds,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
        };

        var result = await _repo.GetPagedAsync(filter, 1, MaxRows, ct);
        var items = result.Items;

        var exportData = BuildExportData(items, result.TotalCount, request, "Overview Report");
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

/// <summary>
/// Handler for ExportDashboardAnalyticsQuery — focuses on login activity, event distribution, and user analytics.
/// </summary>
public sealed class ExportDashboardAnalyticsQueryHandler
    : IQueryHandler<ExportDashboardAnalyticsQuery, ExportResult>
{
    private readonly IAuditLogRepository _repo;
    private readonly IDataScopeService _dataScopeService;
    private readonly IExportService _exportService;
    private readonly ICurrentUser _currentUser;
    private const int MaxRows = 10_000;

    public ExportDashboardAnalyticsQueryHandler(
        IAuditLogRepository repo,
        IDataScopeService dataScopeService,
        IExportService exportService,
        ICurrentUser currentUser
    )
    {
        _repo = repo;
        _dataScopeService = dataScopeService;
        _exportService = exportService;
        _currentUser = currentUser;
    }

    public async Task<Result<ExportResult>> Handle(
        ExportDashboardAnalyticsQuery request,
        CancellationToken ct
    )
    {
        var format = (request.Format ?? "csv").ToLowerInvariant();
        if (format is not ("csv" or "excel" or "pdf"))
            return Result.Failure<ExportResult>(
                new Error("Export.InvalidFormat", "Format must be 'csv', 'excel', or 'pdf'.")
            );

        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("dashboard.view", ct);

        // Focus on login-related events for analytics
        var filter = new AuditLogFilter
        {
            TenantIds = tenantIds,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
        };

        var result = await _repo.GetPagedAsync(filter, 1, MaxRows, ct);
        var items = result.Items;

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

        var exportData = new AuditExportData
        {
            FilterDateFrom = request.DateFrom,
            FilterDateTo = request.DateTo,
            GeneratedAt = DateTime.UtcNow,
            GeneratedBy = _currentUser.Username,
            Rows = rows,
            TotalEvents = result.TotalCount,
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

        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        return format switch
        {
            "excel" => new ExportResult(
                await _exportService.GenerateAnalyticsExcelAsync(exportData, ct),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"analytics-report-{timestamp}.xlsx"
            ),
            "pdf" => new ExportResult(
                await _exportService.GenerateAnalyticsPdfAsync(exportData, ct),
                "application/pdf",
                $"analytics-report-{timestamp}.pdf"
            ),
            _ => new ExportResult(
                await _exportService.GenerateCsvAsync(exportData, ct),
                "text/csv",
                $"analytics-report-{timestamp}.csv"
            ),
        };
    }
}

/// <summary>
/// Handler for ExportDashboardSecurityQuery — focuses on security events, blocked IPs, and threats.
/// </summary>
public sealed class ExportDashboardSecurityQueryHandler
    : IQueryHandler<ExportDashboardSecurityQuery, ExportResult>
{
    private readonly IAuditLogRepository _repo;
    private readonly IDataScopeService _dataScopeService;
    private readonly IExportService _exportService;
    private readonly ICurrentUser _currentUser;
    private const int MaxRows = 10_000;

    // Security-relevant event types
    private static readonly HashSet<string> SecurityEventTypes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "LoginFailed",
        "AccessDenied",
        "AccountLocked",
        "PasswordChanged",
        "PasswordReset",
        "SessionRevoked",
        "TwoFactorFailed",
        "AccountUnlocked",
    };

    public ExportDashboardSecurityQueryHandler(
        IAuditLogRepository repo,
        IDataScopeService dataScopeService,
        IExportService exportService,
        ICurrentUser currentUser
    )
    {
        _repo = repo;
        _dataScopeService = dataScopeService;
        _exportService = exportService;
        _currentUser = currentUser;
    }

    public async Task<Result<ExportResult>> Handle(
        ExportDashboardSecurityQuery request,
        CancellationToken ct
    )
    {
        var format = (request.Format ?? "csv").ToLowerInvariant();
        if (format is not ("csv" or "excel" or "pdf"))
            return Result.Failure<ExportResult>(
                new Error("Export.InvalidFormat", "Format must be 'csv', 'excel', or 'pdf'.")
            );

        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("security.view", ct);

        // Fetch all events in range, then filter to security-specific ones
        var filter = new AuditLogFilter
        {
            TenantIds = tenantIds,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
        };

        var result = await _repo.GetPagedAsync(filter, 1, MaxRows, ct);

        // Focus on security-relevant events
        var securityItems = result
            .Items.Where(a => SecurityEventTypes.Contains(a.EventType) || !a.IsSuccess)
            .ToList();

        var rows = securityItems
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

        var successCount = securityItems.Count(a => a.IsSuccess);
        var failureCount = securityItems.Count(a => !a.IsSuccess);
        var uniqueUsers = securityItems
            .Where(a => a.Username != null)
            .Select(a => a.Username)
            .Distinct()
            .Count();
        var uniqueIPs = securityItems
            .Where(a => a.IpAddress != null)
            .Select(a => a.IpAddress)
            .Distinct()
            .Count();

        var eventDistribution = securityItems
            .GroupBy(a => a.EventType)
            .Select(g => new EventTypeDistribution(
                g.Key,
                g.Count(),
                securityItems.Count > 0 ? Math.Round(g.Count() * 100.0 / securityItems.Count, 1) : 0
            ))
            .OrderByDescending(e => e.Count)
            .ToList();

        var dailyActivity = securityItems
            .GroupBy(a => a.Timestamp.Date)
            .Select(g => new DailyActivityPoint(
                g.Key,
                g.Count(),
                g.Count(a => a.IsSuccess),
                g.Count(a => !a.IsSuccess)
            ))
            .OrderBy(d => d.Date)
            .ToList();

        var topUsers = securityItems
            .Where(a => !string.IsNullOrEmpty(a.Username))
            .GroupBy(a => a.Username!)
            .Select(g => new TopUserEntry(g.Key, g.Count(), g.Count(a => !a.IsSuccess)))
            .OrderByDescending(u => u.EventCount)
            .Take(10)
            .ToList();

        var topIPs = securityItems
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

        var securityEvents = securityItems
            .Where(a => SecurityEventTypes.Contains(a.EventType))
            .GroupBy(a => a.EventType)
            .Select(g => new SecurityEventEntry(g.Key, g.Count(), g.Max(a => a.Timestamp)))
            .OrderByDescending(s => s.Count)
            .ToList();

        var peakHour =
            securityItems.Count > 0
                ? securityItems
                    .GroupBy(a => a.Timestamp.Hour)
                    .OrderByDescending(g => g.Count())
                    .First()
                    .Key.ToString("00") + ":00"
                : null;

        var exportData = new AuditExportData
        {
            FilterDateFrom = request.DateFrom,
            FilterDateTo = request.DateTo,
            GeneratedAt = DateTime.UtcNow,
            GeneratedBy = _currentUser.Username,
            Rows = rows,
            TotalEvents = securityItems.Count,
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
            SecurityEvents = securityEvents,
        };

        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        return format switch
        {
            "excel" => new ExportResult(
                await _exportService.GenerateSecurityExcelAsync(exportData, ct),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"security-report-{timestamp}.xlsx"
            ),
            "pdf" => new ExportResult(
                await _exportService.GenerateSecurityPdfAsync(exportData, ct),
                "application/pdf",
                $"security-report-{timestamp}.pdf"
            ),
            _ => new ExportResult(
                await _exportService.GenerateCsvAsync(exportData, ct),
                "text/csv",
                $"security-report-{timestamp}.csv"
            ),
        };
    }
}
