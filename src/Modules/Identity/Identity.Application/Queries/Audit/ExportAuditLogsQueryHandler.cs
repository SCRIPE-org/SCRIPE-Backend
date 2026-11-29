using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using Identity.Application.Services;

namespace Identity.Application.Queries.Audit;

/// <summary>
/// Handler for ExportAuditLogsQuery - aggregates analytics and generates multi-format exports.
/// </summary>
public sealed class ExportAuditLogsQueryHandler
    : IRequestHandler<ExportAuditLogsQuery, Result<ExportResult>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IExportService _exportService;
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    private const int MaxExportRows = 10_000;

    /// <summary>
    /// Initializes a new instance of <see cref="ExportAuditLogsQueryHandler"/>.
    /// </summary>
    /// <param name="auditLogRepository">Repository for querying audit log entries.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="exportService">Service for rendering exported datasets into CSV, Excel, or PDF files.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="restrictedFieldsResolver">Optional field-level security restricted fields resolver.</param>
    public ExportAuditLogsQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        IExportService exportService,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _exportService = exportService;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    /// <summary>
    /// Handles <see cref="ExportAuditLogsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<ExportResult>> Handle(
        ExportAuditLogsQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsAuthenticated)
            return Result.Failure<ExportResult>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("audit.export"))
            return Result.Failure<ExportResult>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permission: audit.export."
                )
            );

        // Validate format
        var format = (request.Format ?? "csv").ToLowerInvariant();
        if (format is not ("csv" or "excel" or "pdf"))
            return Result.Failure<ExportResult>(
                Error.Validation("Export.InvalidFormat", "Format must be 'csv', 'excel', or 'pdf'.")
            );

        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.export", ct);

        var filter = new AuditLogFilter
        {
            TenantIds = tenantIds,
            EventType = request.EventType,
            Username = request.Username,
            EntityType = request.EntityType,
            Search = request.Search,
            CorrelationId = request.CorrelationId,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
            IsSuccess = request.IsSuccess,
        };

        // Fetch data
        var result = await _auditLogRepository.GetPagedAsync(filter, 1, MaxExportRows, ct);
        var items = result.Items;

        // Build export rows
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

        // ── Compute Analytics ──────────────────────────────
        var totalEvents = result.TotalCount;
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

        // Event distribution
        var eventDistribution = items
            .GroupBy(a => a.EventType)
            .Select(g => new EventTypeDistribution(
                g.Key,
                g.Count(),
                items.Count > 0 ? Math.Round(g.Count() * 100.0 / items.Count, 1) : 0
            ))
            .OrderByDescending(e => e.Count)
            .ToList();

        // Daily activity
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

        // Top users
        var topUsers = items
            .Where(a => !string.IsNullOrEmpty(a.Username))
            .GroupBy(a => a.Username!)
            .Select(g => new TopUserEntry(g.Key, g.Count(), g.Count(a => !a.IsSuccess)))
            .OrderByDescending(u => u.EventCount)
            .Take(10)
            .ToList();

        // Top IPs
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

        // Security events
        var securityEventTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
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
        var securityEvents = items
            .Where(a => securityEventTypes.Contains(a.EventType))
            .GroupBy(a => a.EventType)
            .Select(g => new SecurityEventEntry(g.Key, g.Count(), g.Max(a => a.Timestamp)))
            .OrderByDescending(s => s.Count)
            .ToList();

        // Peak hour
        var peakHour =
            items.Count > 0
                ? items
                    .GroupBy(a => a.Timestamp.Hour)
                    .OrderByDescending(g => g.Count())
                    .First()
                    .Key.ToString("00") + ":00"
                : null;

        // Assemble export data
        var exportData = new AuditExportData
        {
            FilterEventType = request.EventType,
            FilterUsername = request.Username,
            FilterEntityType = request.EntityType,
            FilterSearch = request.Search,
            FilterDateFrom = request.DateFrom,
            FilterDateTo = request.DateTo,
            FilterIsSuccess = request.IsSuccess,
            GeneratedAt = DateTime.UtcNow,
            GeneratedBy = _currentUser.Username,
            Rows = rows,
            TotalEvents = totalEvents,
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

        // Scrub restricted audit fields across all export formats (CSV, Excel, PDF)
        var restrictedFields = await AuditExportRedactionHelper.ResolveRestrictedFieldsAsync(
            _restrictedFieldsResolver,
            _currentUser,
            ct,
            "audit"
        );
        exportData = AuditExportRedactionHelper.Scrub(exportData, restrictedFields);

        // ── Generate Export ────────────────────────────────
        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");

        return format switch
        {
            "excel" => new ExportResult(
                await _exportService.GenerateExcelReportAsync(exportData, ct),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"audit-report-{timestamp}.xlsx"
            ),

            "pdf" => new ExportResult(
                await _exportService.GeneratePdfReportAsync(exportData, ct),
                "application/pdf",
                $"audit-report-{timestamp}.pdf"
            ),

            _ => new ExportResult(
                await _exportService.GenerateCsvAsync(exportData, ct),
                "text/csv",
                $"audit-logs-{timestamp}.csv"
            ),
        };
    }
}
