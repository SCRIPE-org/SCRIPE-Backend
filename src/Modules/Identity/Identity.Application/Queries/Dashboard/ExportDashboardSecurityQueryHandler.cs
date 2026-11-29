using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Services;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Handler for ExportDashboardSecurityQuery — focuses on security events, blocked IPs, and threats.
/// </summary>
public sealed class ExportDashboardSecurityQueryHandler
    : IRequestHandler<ExportDashboardSecurityQuery, Result<ExportResult>>
{
    private readonly IAuditLogRepository _repo;
    private readonly IDataScopeService _dataScopeService;
    private readonly IExportService _exportService;
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;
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

    /// <summary>
    /// Initializes a new instance of <see cref="ExportDashboardSecurityQueryHandler"/>.
    /// </summary>
    /// <param name="repo">Repository for querying user group entities.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="exportService">Service for rendering exported datasets into CSV, Excel, or PDF files.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="restrictedFieldsResolver">Optional field-level security restricted fields resolver.</param>
    public ExportDashboardSecurityQueryHandler(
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
    /// Handles <see cref="ExportDashboardSecurityQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<ExportResult>> Handle(
        ExportDashboardSecurityQuery request,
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
                !_currentUser.HasPermission("security.view")
                || !_currentUser.HasPermission("audit.export")
            )
        )
        {
            return Result.Failure<ExportResult>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permissions: security.view and audit.export."
                )
            );
        }

        var format = (request.Format ?? "csv").ToLowerInvariant();
        if (format is not ("csv" or "excel" or "pdf"))
            return Result.Failure<ExportResult>(
                Error.Validation("Export.InvalidFormat", "Format must be 'csv', 'excel', or 'pdf'.")
            );

        var securityTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "security.view",
            ct
        );
        var exportTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "audit.export",
            ct
        );
        var tenantIds = AuditExportRedactionHelper.IntersectTenantScopes(
            securityTenantIds,
            exportTenantIds
        );

        IReadOnlyList<AuditLog> pagedItems;
        if (tenantIds is { Count: 0 })
        {
            pagedItems = [];
        }
        else
        {
            // Fetch all events in range, then filter to security-specific ones
            var filter = new AuditLogFilter
            {
                TenantIds = tenantIds,
                DateFrom = request.DateFrom,
                DateTo = request.DateTo,
            };

            var result = await _repo.GetPagedAsync(filter, 1, MaxRows, ct);
            pagedItems = result.Items;
        }

        // Focus on security-relevant events
        var securityItems = pagedItems
            .Where(a => SecurityEventTypes.Contains(a.EventType) || !a.IsSuccess)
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
                    .Key.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":00"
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

        var restrictedFields = await AuditExportRedactionHelper.ResolveRestrictedFieldsAsync(
            _restrictedFieldsResolver,
            _currentUser,
            ct,
            "audit",
            "dashboard",
            "security"
        );
        exportData = AuditExportRedactionHelper.Scrub(exportData, restrictedFields);

        var timestamp = DateTime.UtcNow.ToString(
            "yyyyMMdd-HHmmss",
            System.Globalization.CultureInfo.InvariantCulture
        );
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
