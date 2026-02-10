using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Messaging;

namespace Identity.Application.Queries.Audit;

/// <summary>
/// Handler for GetAuditLogsQuery - returns paginated, filtered audit logs.
/// </summary>
public sealed class GetAuditLogsQueryHandler
    : IQueryHandler<GetAuditLogsQuery, PagedResult<AuditLogListResponse>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;

    public GetAuditLogsQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<PagedResult<AuditLogListResponse>>> Handle(
        GetAuditLogsQuery request,
        CancellationToken ct
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.view", ct);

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

        var result = await _auditLogRepository.GetPagedAsync(
            filter,
            request.Page,
            request.PageSize,
            ct
        );

        var dtos = result
            .Items.Select(a => new AuditLogListResponse(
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

        return new PagedResult<AuditLogListResponse>(
            dtos,
            result.TotalCount,
            request.Page,
            request.PageSize
        );
    }
}

/// <summary>
/// Handler for GetAuditLogDetailQuery - returns full audit entry with old/new values.
/// </summary>
public sealed class GetAuditLogDetailQueryHandler
    : IQueryHandler<GetAuditLogDetailQuery, AuditLogDetailResponse>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;

    public GetAuditLogDetailQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
    }

    public async Task<Result<AuditLogDetailResponse>> Handle(
        GetAuditLogDetailQuery request,
        CancellationToken ct
    )
    {
        var entry = await _auditLogRepository.GetByIdAsync(request.Id, ct);
        if (entry == null)
            return Result.Failure<AuditLogDetailResponse>(
                new Error("AuditLog.NotFound", "Audit log entry not found.")
            );

        // Verify tenant scope: user can only view logs they have access to
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.view", ct);
        if (
            tenantIds != null
            && entry.TenantId.HasValue
            && !tenantIds.Contains(entry.TenantId.Value)
        )
            return Result.Failure<AuditLogDetailResponse>(
                new Error(
                    "AuditLog.AccessDenied",
                    "You do not have access to this audit log entry."
                )
            );

        return new AuditLogDetailResponse(
            entry.Id,
            entry.EventType,
            entry.HttpMethod,
            entry.Endpoint,
            entry.EntityType,
            entry.EntityId,
            entry.OldValues,
            entry.NewValues,
            entry.ChangedProperties,
            entry.Username,
            entry.UserId,
            entry.IsAdmin,
            entry.IpAddress,
            entry.UserAgent,
            entry.CorrelationId,
            entry.StatusCode,
            entry.DurationMs,
            entry.IsSuccess,
            entry.ErrorMessage,
            entry.Timestamp,
            entry.Metadata,
            entry.TenantId
        );
    }
}

/// <summary>
/// Handler for ExportAuditLogsQuery - aggregates analytics and generates multi-format exports.
/// </summary>
public sealed class ExportAuditLogsQueryHandler : IQueryHandler<ExportAuditLogsQuery, ExportResult>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IExportService _exportService;
    private readonly ICurrentUser _currentUser;

    private const int MaxExportRows = 10_000;

    public ExportAuditLogsQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        IExportService exportService,
        ICurrentUser currentUser
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _exportService = exportService;
        _currentUser = currentUser;
    }

    public async Task<Result<ExportResult>> Handle(
        ExportAuditLogsQuery request,
        CancellationToken ct
    )
    {
        // Validate format
        var format = (request.Format ?? "csv").ToLowerInvariant();
        if (format is not ("csv" or "excel" or "pdf"))
            return Result.Failure<ExportResult>(
                new Error("Export.InvalidFormat", "Format must be 'csv', 'excel', or 'pdf'.")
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
