using System.Globalization;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using Core.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Shared bounded audit log loader, telemetry aggregator, and FLS-redaction helper
/// for Identity audit/dashboard exports and <see cref="Core.Application.Documents.IReportDatasetProvider"/>.
/// </summary>
public static class AuditExportDataBuilder
{
    public const int MaxExportRows = 10_000;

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
    /// Queries a bounded page of audit logs, computes event distributions and daily/user/IP aggregates,
    /// and applies field-level security redaction across the specified RBAC resources.
    /// </summary>
    public static async Task<AuditExportData> BuildAsync(
        IAuditLogRepository repository,
        IReadOnlyList<Guid>? tenantIds,
        AuditReportModelBuilder.AuditReportScope scope,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver? restrictedFieldsResolver,
        string? eventType = null,
        string? username = null,
        string? entityType = null,
        string? search = null,
        string? correlationId = null,
        DateTime? dateFrom = null,
        DateTime? dateTo = null,
        bool? isSuccess = null,
        int maxRows = MaxExportRows,
        CancellationToken ct = default
    )
    {
        var boundedRows = Math.Clamp(maxRows, 1, MaxExportRows);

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
                EventType = eventType,
                Username = username,
                EntityType = entityType,
                Search = search,
                CorrelationId = correlationId,
                DateFrom = dateFrom,
                DateTo = dateTo,
                IsSuccess = isSuccess,
            };

            var paged = await repository.GetPagedAsync(filter, 1, boundedRows, ct);
            items = paged.Items;
            totalCount = paged.TotalCount;
        }

        if (scope == AuditReportModelBuilder.AuditReportScope.Security)
        {
            items = items
                .Where(a => SecurityEventTypes.Contains(a.EventType) || !a.IsSuccess)
                .ToList();
            totalCount = items.Count;
        }

        var rows = items
            .Select(a => new AuditExportRow(
                a.Id,
                a.EventType,
                a.HttpMethod,
                a.Endpoint,
                a.EntityType,
                a.EntityId,
                a.Username,
                a.IsOperationalUser,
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
        var uniqueIps = items
            .Where(a => a.IpAddress != null)
            .Select(a => a.IpAddress)
            .Distinct()
            .Count();

        var eventDistribution = items
            .GroupBy(a => a.EventType)
            .Select(g => new EventTypeDistribution(
                g.Key,
                g.Count(),
                items.Count > 0 ? Math.Round(g.Count() * 100.0 / items.Count, 1) : 0.0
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

        var topIps = items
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

        var securityEvents = items
            .Where(a => SecurityEventTypes.Contains(a.EventType))
            .GroupBy(a => a.EventType)
            .Select(g => new SecurityEventEntry(g.Key, g.Count(), g.Max(a => a.Timestamp)))
            .OrderByDescending(s => s.Count)
            .ToList();

        var peakHour =
            items.Count > 0
                ? items
                    .GroupBy(a => a.Timestamp.Hour)
                    .OrderByDescending(g => g.Count())
                    .First()
                    .Key.ToString("00", CultureInfo.InvariantCulture) + ":00"
                : null;

        var exportData = new AuditExportData
        {
            FilterEventType = eventType,
            FilterUsername = username,
            FilterEntityType = entityType,
            FilterSearch = search,
            FilterDateFrom = dateFrom,
            FilterDateTo = dateTo,
            FilterIsSuccess = isSuccess,
            GeneratedAt = DateTime.UtcNow,
            GeneratedBy = currentUser.Username,
            Rows = rows,
            TotalEvents = totalCount,
            SuccessCount = successCount,
            FailureCount = failureCount,
            UniqueUsers = uniqueUsers,
            UniqueIPs = uniqueIps,
            TopEventType = eventDistribution.FirstOrDefault()?.EventType,
            PeakHour = peakHour,
            EventDistribution = eventDistribution,
            DailyActivity = dailyActivity,
            TopUsers = topUsers,
            TopIPs = topIps,
            SecurityEvents = securityEvents,
        };

        var flsResources = scope switch
        {
            AuditReportModelBuilder.AuditReportScope.Security => ["audit", "dashboard", "security"],
            AuditReportModelBuilder.AuditReportScope.Overview
            or AuditReportModelBuilder.AuditReportScope.Analytics => ["audit", "dashboard"],
            _ => new[] { "audit" },
        };

        var restrictedFields = await AuditExportRedactionHelper.ResolveRestrictedFieldsAsync(
            restrictedFieldsResolver,
            currentUser,
            ct,
            flsResources
        );

        return AuditExportRedactionHelper.Scrub(exportData, restrictedFields);
    }
}
