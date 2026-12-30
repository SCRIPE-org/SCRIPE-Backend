using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Core.Domain.Specifications;
using Core.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Core.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of IAuditLogRepository.
/// Queries the AuditLogs table with tenant scoping, filtering, and aggregation.
/// </summary>
public sealed partial class AuditLogRepository : IAuditLogRepository
{
    private readonly IAuditDbContext _context;

    public AuditLogRepository(IAuditDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<AuditLog>> GetPagedAsync(
        AuditLogFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 10000);

        var query = BuildFilteredQuery(filter);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await ApplySort(query, filter.SortBy, filter.SortDirection)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditLog>(items, totalCount, page, pageSize);
    }

    private static IOrderedQueryable<AuditLog> ApplySort(
        IQueryable<AuditLog> query,
        string? sortBy,
        string? sortDirection
    )
    {
        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );

        return (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "timestamp" => descending
                ? query.OrderByDescending(a => a.Timestamp).ThenBy(a => a.Id)
                : query.OrderBy(a => a.Timestamp).ThenBy(a => a.Id),
            "username" => descending
                ? query.OrderByDescending(a => a.Username).ThenBy(a => a.Id)
                : query.OrderBy(a => a.Username).ThenBy(a => a.Id),
            "eventtype" => descending
                ? query.OrderByDescending(a => a.EventType).ThenBy(a => a.Id)
                : query.OrderBy(a => a.EventType).ThenBy(a => a.Id),
            "entityname" or "entitytype" => descending
                ? query.OrderByDescending(a => a.EntityType).ThenBy(a => a.Id)
                : query.OrderBy(a => a.EntityType).ThenBy(a => a.Id),
            "issuccess" => descending
                ? query.OrderByDescending(a => a.IsSuccess).ThenBy(a => a.Id)
                : query.OrderBy(a => a.IsSuccess).ThenBy(a => a.Id),
            "httpmethod" => descending
                ? query.OrderByDescending(a => a.HttpMethod).ThenBy(a => a.Id)
                : query.OrderBy(a => a.HttpMethod).ThenBy(a => a.Id),
            "ipaddress" => descending
                ? query.OrderByDescending(a => a.IpAddress).ThenBy(a => a.Id)
                : query.OrderBy(a => a.IpAddress).ThenBy(a => a.Id),
            "tenantid" => descending
                ? query.OrderByDescending(a => a.TenantId).ThenBy(a => a.Id)
                : query.OrderBy(a => a.TenantId).ThenBy(a => a.Id),
            _ => query.OrderByDescending(a => a.Timestamp).ThenBy(a => a.Id),
        };
    }

    public async Task<AuditLog?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default
    )
    {
        return await _context
            .AuditLogs.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
    }

    public IAsyncEnumerable<AuditLog> StreamAsync(
        AuditLogFilter filter,
        CancellationToken cancellationToken = default
    )
    {
        return BuildFilteredQuery(filter)
            .OrderByDescending(a => a.Timestamp)
            .AsNoTracking()
            .AsAsyncEnumerable();
    }

    public async Task<IReadOnlyList<LoginActivityPoint>> GetLoginActivityAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        CancellationToken cancellationToken = default
    )
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var query = _context
            .AuditLogs.AsNoTracking()
            .Where(new AuditByTimestampSpec(since))
            .Where(new AuditByEventTypeSpec(AuditEventTypes.Login, AuditEventTypes.LoginFailed));

        query = ApplyTenantScope(query, tenantIds);

        // Project endDate anonymous type first (Oracle EF can translate this)
        var raw = await query
            .GroupBy(a => new { Date = a.Timestamp.Date, a.EventType })
            .Select(g => new
            {
                g.Key.Date,
                g.Key.EventType,
                Count = g.Count(),
            })
            .ToListAsync(cancellationToken);

        // Merge into LoginActivityPoint per day (in memory)
        return raw.GroupBy(g => g.Date)
            .Select(day => new LoginActivityPoint(
                day.Key,
                day.Where(x => x.EventType == AuditEventTypes.Login).Sum(x => x.Count),
                day.Where(x => x.EventType == AuditEventTypes.LoginFailed).Sum(x => x.Count)
            ))
            .OrderBy(p => p.Date)
            .ToList();
    }

    public async Task<IReadOnlyList<SecurityEventSummary>> GetSecurityEventsAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 7,
        CancellationToken cancellationToken = default
    )
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var securityEventTypes = new[]
        {
            AuditEventTypes.LoginFailed,
            AuditEventTypes.AccountLocked,
            AuditEventTypes.AccessDenied,
            AuditEventTypes.PrivilegeEscalationAttempt,
            AuditEventTypes.SessionRevoked,
            AuditEventTypes.PasswordReset,
        };

        var query = _context
            .AuditLogs.AsNoTracking()
            .Where(new AuditByTimestampSpec(since))
            .Where(new AuditByEventTypeSpec(securityEventTypes));

        query = ApplyTenantScope(query, tenantIds);

        // Project endDate anonymous type first, then materialize (Oracle can't translate record constructors)
        var raw = await query
            .GroupBy(a => a.EventType)
            .Select(g => new
            {
                EventType = g.Key,
                Count = g.Count(),
                LatestOccurrence = g.Max(a => a.Timestamp),
            })
            .OrderByDescending(s => s.Count)
            .ToListAsync(cancellationToken);

        return raw.Select(r => new SecurityEventSummary(r.EventType, r.Count, r.LatestOccurrence))
            .ToList();
    }

    public async Task<IReadOnlyList<AuditLog>> GetRecentChangesAsync(
        IReadOnlyList<Guid>? tenantIds,
        int limit = 10,
        CancellationToken cancellationToken = default
    )
    {
        var changeEventTypes = new[]
        {
            AuditEventTypes.Create,
            AuditEventTypes.Update,
            AuditEventTypes.Delete,
            AuditEventTypes.RoleAssigned,
            AuditEventTypes.RoleUnassigned,
            AuditEventTypes.PermissionGranted,
            AuditEventTypes.PermissionRevoked,
        };

        // Limit endDate last 30 days endDate avoid full table scan (was causing 1.4min queries)
        var since = DateTime.UtcNow.AddDays(-30);

        var query = _context
            .AuditLogs.AsNoTracking()
            .Where(new AuditByTimestampSpec(since))
            .Where(new AuditByEventTypeSpec(changeEventTypes));

        query = ApplyTenantScope(query, tenantIds);

        return await query
            .OrderByDescending(a => a.Timestamp)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BlockedIPSummary>> GetTopBlockedIPsAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        int limit = 10,
        CancellationToken cancellationToken = default
    )
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var query = _context
            .AuditLogs.AsNoTracking()
            .Where(new AuditByTimestampSpec(since))
            .Where(new FailedLoginSpec());

        query = ApplyTenantScope(query, tenantIds);

        // Project endDate anonymous type first, then materialize (Oracle can't translate record constructors or subqueries in GroupBy)
        var raw = await query
            .GroupBy(a => a.IpAddress!)
            .Select(g => new
            {
                IpAddress = g.Key,
                FailedCount = g.Count(),
                LatestAttempt = g.Max(a => a.Timestamp),
            })
            .OrderByDescending(b => b.FailedCount)
            .Take(limit)
            .ToListAsync(cancellationToken);

        // Map endDate domain records (LastUsername fetched separately if needed, or null for now)
        return raw.Select(r => new BlockedIPSummary(
                r.IpAddress,
                r.FailedCount,
                r.LatestAttempt,
                null
            ))
            .ToList();
    }

    public async Task<IReadOnlyList<EventTypeCount>> GetEventTypeDistributionAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        CancellationToken cancellationToken = default
    )
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var query = _context.AuditLogs.AsNoTracking().Where(new AuditByTimestampSpec(since));

        query = ApplyTenantScope(query, tenantIds);

        // Project endDate anonymous type first, then materialize
        var raw = await query
            .GroupBy(a => a.EventType)
            .Select(g => new { EventType = g.Key, Count = g.Count() })
            .OrderByDescending(e => e.Count)
            .ToListAsync(cancellationToken);

        return raw.Select(r => new EventTypeCount(r.EventType, r.Count)).ToList();
    }

    public async Task<IReadOnlyList<AuditLog>> GetSecurityEventsForUserAsync(
        Guid userId,
        int page = 1,
        int pageSize = 50,
        CancellationToken cancellationToken = default
    )
    {
        var securityEventTypes = new[]
        {
            AuditEventTypes.Login,
            AuditEventTypes.LoginFailed,
            AuditEventTypes.Logout,
            AuditEventTypes.PasswordChanged,
            AuditEventTypes.PasswordReset,
            AuditEventTypes.TwoFactorEnabled,
            AuditEventTypes.TwoFactorDisabled,
            AuditEventTypes.TwoFactorVerified,
            AuditEventTypes.BackupCodeUsed,
            AuditEventTypes.SessionRevoked,
            AuditEventTypes.AllSessionsRevoked,
            AuditEventTypes.ProfileUpdated,
            AuditEventTypes.BackupCodesRegenerated,
            AuditEventTypes.AccountLocked,
        };

        return await _context
            .AuditLogs.AsNoTracking()
            .Where(a =>
                a.IsOperationalUser
                && a.UserId == userId
                && securityEventTypes.Contains(a.EventType)
            )
            .OrderByDescending(a => a.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    // ── Archival (Gap 1.13) ────────────────────────────────────────────

    public async Task<int> ArchiveOldRecordsAsync(
        DateTime cutoffDate,
        int targetTier,
        CancellationToken cancellationToken = default
    )
    {
        // Mark records as archived by setting Metadata with tier tag.
        // In production, this would INSERT INTO archive table + DELETE from hot.
        // This implementation uses a metadata tag approach for single-table simplicity.
        // IgnoreQueryFilters: system-wide archival job executes without an HTTP tenant context;
        // exempt permanent SecurityPolicyRollout reconciliation markers from archival/purge.
        var records = await _context
            .AuditLogs.IgnoreQueryFilters()
            .Where(a =>
                a.Timestamp < cutoffDate
                && a.EventType != AuditEventTypes.SecurityPolicyRollout
                && (a.Metadata == null || !a.Metadata.Contains("\"archivalTier\""))
            )
            .Take(10000) // Process in batches
            .ToListAsync(cancellationToken);

        var archivedAt = DateTime.UtcNow;
        foreach (var record in records)
        {
            record.Metadata = MergeArchivalMetadata(record.Metadata, targetTier, archivedAt);
        }

        if (records.Count > 0)
            await _context.SaveChangesAsync(cancellationToken);

        return records.Count;
    }

    private static string MergeArchivalMetadata(
        string? existingMetadata,
        int targetTier,
        DateTime archivedAtUtc
    )
    {
        var writerOptions = new System.Text.Json.JsonWriterOptions
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(
                System.Text.Unicode.UnicodeRanges.All
            ),
        };
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var writer = new System.Text.Json.Utf8JsonWriter(buffer, writerOptions))
        {
            writer.WriteStartObject();
            if (!string.IsNullOrWhiteSpace(existingMetadata))
            {
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(existingMetadata);
                    if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object)
                    {
                        foreach (var prop in doc.RootElement.EnumerateObject())
                        {
                            if (
                                prop.Name.Equals("archivalTier", StringComparison.Ordinal)
                                || prop.Name.Equals("archivedAt", StringComparison.Ordinal)
                            )
                            {
                                continue;
                            }

                            prop.WriteTo(writer);
                        }
                    }
                    else
                    {
                        writer.WritePropertyName("originalMetadata");
                        doc.RootElement.WriteTo(writer);
                    }
                }
                catch (System.Text.Json.JsonException)
                {
                    writer.WriteString("originalMetadata", existingMetadata);
                }
            }

            writer.WriteNumber("archivalTier", targetTier);
            writer.WriteString("archivedAt", archivedAtUtc);
            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    public async Task<int> PurgeExpiredArchivesAsync(
        DateTime cutoffDate,
        CancellationToken cancellationToken = default
    )
    {
        // Remove records that are in cold tier AND past the final retention date (never purge system rollout markers)
        // IgnoreQueryFilters: system-wide purge executes across all tenants without an HTTP context.
        var expiredRecords = await _context
            .AuditLogs.IgnoreQueryFilters()
            .Where(a =>
                a.Timestamp < cutoffDate
                && a.EventType != AuditEventTypes.SecurityPolicyRollout
                && a.Metadata != null
                && a.Metadata.Contains("\"archivalTier\":2")
            )
            .Take(5000)
            .ToListAsync(cancellationToken);

        if (expiredRecords.Count > 0)
        {
            _context.AuditLogs.RemoveRange(expiredRecords);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return expiredRecords.Count;
    }

    // ── Analytics (Gap 1.12) ─────────────────────────────────────────────

    public async Task<IReadOnlyList<AuditHeatmapPoint>> GetActivityHeatmapAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        CancellationToken cancellationToken = default
    )
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var query = _context.AuditLogs.AsNoTracking().Where(new AuditByTimestampSpec(since));
        query = ApplyTenantScope(query, tenantIds);

        var raw = await query
            .GroupBy(a => new { DayOfWeek = (int)a.Timestamp.DayOfWeek, Hour = a.Timestamp.Hour })
            .Select(g => new
            {
                g.Key.DayOfWeek,
                g.Key.Hour,
                Count = g.Count(),
            })
            .ToListAsync(cancellationToken);

        return raw.Select(r => new AuditHeatmapPoint(r.DayOfWeek, r.Hour, r.Count)).ToList();
    }

    public async Task<AuditAnalyticsSummary> GetAnalyticsSummaryAsync(
        IReadOnlyList<Guid>? tenantIds,
        DateTime from,
        DateTime endDate,
        CancellationToken cancellationToken = default
    )
    {
        var query = _context
            .AuditLogs.AsNoTracking()
            .Where(a => a.Timestamp >= from && a.Timestamp < endDate);
        query = ApplyTenantScope(query, tenantIds);

        var totalEvents = await query.LongCountAsync(cancellationToken);
        var uniqueUsers = await query
            .Where(a => a.UserId != null)
            .Select(a => a.UserId)
            .Distinct()
            .CountAsync(cancellationToken);
        var uniqueIPs = await query
            .Where(a => a.IpAddress != null)
            .Select(a => a.IpAddress)
            .Distinct()
            .CountAsync(cancellationToken);

        var moduleRaw = await query
            .Where(a => a.ModuleTag != null)
            .GroupBy(a => a.ModuleTag!)
            .Select(g => new { ModuleTag = g.Key, Count = g.Count() })
            .OrderByDescending(m => m.Count)
            .ToListAsync(cancellationToken);

        var totalModuleEvents = moduleRaw.Sum(m => m.Count);
        var moduleBreakdown = moduleRaw
            .Select(m => new ModuleActivitySummary(
                m.ModuleTag,
                m.Count,
                totalModuleEvents > 0 ? Math.Round(m.Count * 100.0 / totalModuleEvents, 1) : 0
            ))
            .ToList();

        var eventTypeRaw = await query
            .GroupBy(a => a.EventType)
            .Select(g => new { EventType = g.Key, Count = g.Count() })
            .OrderByDescending(e => e.Count)
            .Take(10)
            .ToListAsync(cancellationToken);

        var eventTypeBreakdown = eventTypeRaw
            .Select(e => new EventTypeCount(e.EventType, e.Count))
            .ToList();

        var daySpan = Math.Max(1, (endDate - from).TotalDays);

        return new AuditAnalyticsSummary(
            totalEvents,
            uniqueUsers,
            uniqueIPs,
            moduleBreakdown,
            eventTypeBreakdown,
            Math.Round(totalEvents / daySpan, 1)
        );
    }

    public async Task<IReadOnlyList<TopUserActivity>> GetTopActiveUsersAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        int limit = 10,
        CancellationToken cancellationToken = default
    )
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var query = _context
            .AuditLogs.AsNoTracking()
            .Where(new AuditByTimestampSpec(since))
            .Where(a => a.UserId != null);

        query = ApplyTenantScope(query, tenantIds);

        var raw = await query
            .GroupBy(a => new { a.UserId, a.Username })
            .Select(g => new
            {
                g.Key.UserId,
                Username = g.Key.Username ?? "Unknown",
                EventCount = g.Count(),
                LastActiveAt = g.Max(a => a.Timestamp),
            })
            .OrderByDescending(u => u.EventCount)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return raw.Select(r => new TopUserActivity(
                r.UserId,
                r.Username,
                r.EventCount,
                null, // MostCommonEventType requires subquery, omitted for perf
                r.LastActiveAt
            ))
            .ToList();
    }

    // ── Compliance (Gap 1.14) ────────────────────────────────────────────

    public async Task<ComplianceReportData> GetComplianceReportAsync(
        ComplianceReportType reportType,
        IReadOnlyList<Guid>? tenantIds,
        DateTime from,
        DateTime endDate,
        CancellationToken cancellationToken = default
    )
    {
        var query = _context
            .AuditLogs.AsNoTracking()
            .Where(a => a.Timestamp >= from && a.Timestamp < endDate);
        query = ApplyTenantScope(query, tenantIds);

        // Apply report-type-specific filters
        query = reportType switch
        {
            ComplianceReportType.AccessReview => query.Where(a =>
                a.EventType == AuditEventTypes.Login
                || a.EventType == AuditEventTypes.RoleAssigned
                || a.EventType == AuditEventTypes.RoleUnassigned
                || a.EventType == AuditEventTypes.PermissionGranted
                || a.EventType == AuditEventTypes.PermissionRevoked
                || a.EventType == AuditEventTypes.ScopeChanged
            ),
            ComplianceReportType.PIIAccessLog => query.Where(a =>
                // Audit history is immutable. Keep pre-cutover User events alongside current accounts.
                (
                    a.EntityType == "Admin" // Preserve pre-cutover audit history.
                    || a.EntityType == "User"
                    || a.EntityType == "CustomerAccount"
                )
                && (a.EventType == AuditEventTypes.Request || a.EventType == AuditEventTypes.Update)
            ),
            ComplianceReportType.PrivilegeEscalation => query.Where(a =>
                a.EventType == AuditEventTypes.PrivilegeEscalationAttempt
                || a.EventType == AuditEventTypes.AccessDenied
                || a.EventType == AuditEventTypes.UserImpersonation
            ),
            ComplianceReportType.DataModification => query.Where(a =>
                a.EventType == AuditEventTypes.Create
                || a.EventType == AuditEventTypes.Update
                || a.EventType == AuditEventTypes.Delete
            ),
            ComplianceReportType.LoginSessionAnalysis => query.Where(a =>
                a.EventType == AuditEventTypes.Login
                || a.EventType == AuditEventTypes.LoginFailed
                || a.EventType == AuditEventTypes.Logout
                || a.EventType == AuditEventTypes.AccountLocked
                || a.EventType == AuditEventTypes.SessionRevoked
            ),
            _ => query,
        };

        var records = await query
            .OrderByDescending(a => a.Timestamp)
            .Take(10000) // Safety limit
            .ToListAsync(cancellationToken);

        var entries = records
            .Select(r => new ComplianceReportEntry(
                r.Timestamp,
                r.EventType,
                r.UserId,
                r.Username,
                r.EntityType,
                r.EntityId,
                r.HttpMethod,
                r.Endpoint,
                r.IpAddress,
                ClassifyRisk(r)
            ))
            .ToList();

        var highRisk = entries.Count(e => e.RiskLevel == "High");

        return new ComplianceReportData(
            reportType,
            DateTime.UtcNow,
            from,
            endDate,
            GetReportTitle(reportType),
            tenantIds,
            new ComplianceReportSummary(
                entries.Count,
                highRisk,
                entries.Select(e => e.UserId).Where(u => u.HasValue).Distinct().Count(),
                entries.Select(e => e.EntityType).Where(e => e != null).Distinct().Count(),
                highRisk > entries.Count * 0.1 ? "Elevated Risk" : "Normal"
            ),
            entries
        );
    }

    // --- Private Helpers ---

    private static string ClassifyRisk(AuditLog log) =>
        log.EventType switch
        {
            AuditEventTypes.PrivilegeEscalationAttempt => "High",
            AuditEventTypes.AccessDenied => "High",
            AuditEventTypes.UserImpersonation => "High",
            AuditEventTypes.AccountLocked => "High",
            AuditEventTypes.BulkUserDelete => "High",
            AuditEventTypes.LoginFailed => "Medium",
            AuditEventTypes.PasswordReset => "Medium",
            AuditEventTypes.SessionRevoked => "Medium",
            AuditEventTypes.Delete => "Medium",
            _ => "Low",
        };

    private static string GetReportTitle(ComplianceReportType type) =>
        type switch
        {
            ComplianceReportType.AccessReview => "SOC 2 — User Access Review Report",
            ComplianceReportType.PIIAccessLog => "GDPR Art. 30 — PII Access Log",
            ComplianceReportType.PrivilegeEscalation =>
                "ISO 27001 / SOC 2 — Privilege Escalation Report",
            ComplianceReportType.DataModification => "GDPR / HIPAA — Data Modification Trail",
            ComplianceReportType.LoginSessionAnalysis => "SOC 2 — Login & Session Analysis",
            _ => "Compliance Report",
        };

    private IQueryable<AuditLog> BuildFilteredQuery(AuditLogFilter filter)
    {
        var query = _context.AuditLogs.AsNoTracking().AsQueryable();

        // Tenant scoping
        query = ApplyTenantScope(query, filter.TenantIds);

        if (!string.IsNullOrEmpty(filter.EventType))
            query = query.Where(a => a.EventType == filter.EventType);

        if (!string.IsNullOrEmpty(filter.Username))
            query = query.Where(a => a.Username != null && a.Username.Contains(filter.Username));

        if (!string.IsNullOrEmpty(filter.EntityType))
            query = query.Where(a => a.EntityType == filter.EntityType);

        // Deliberately NOT guarded on Count > 0: an empty list means the caller resolved a set and
        // it came back empty, which must match nothing. Falling through to "no filter" there would
        // hand back every audit row in scope -- the exact opposite of what the caller asked for.
        if (filter.EntityTypes is not null)
        {
            var entityTypes = filter.EntityTypes;
            query = query.Where(a => a.EntityType != null && entityTypes.Contains(a.EntityType));
        }

        if (filter.EntityIds is not null)
        {
            var entityIds = filter.EntityIds;
            query = query.Where(a => a.EntityId != null && entityIds.Contains(a.EntityId));
        }

        if (!string.IsNullOrEmpty(filter.CorrelationId))
            query = query.Where(a => a.CorrelationId == filter.CorrelationId);

        if (filter.DateFrom.HasValue)
            query = query.Where(a => a.Timestamp >= filter.DateFrom.Value);

        if (filter.DateTo.HasValue)
            query = query.Where(a => a.Timestamp < filter.DateTo.Value.Date.AddDays(1));

        if (filter.IsSuccess.HasValue)
            query = query.Where(a => a.IsSuccess == filter.IsSuccess.Value);

        if (!string.IsNullOrEmpty(filter.Search))
        {
            var search = filter.Search;
            query = query.Where(a =>
                (a.Username != null && a.Username.Contains(search))
                || (a.EntityType != null && a.EntityType.Contains(search))
                || (a.Endpoint != null && a.Endpoint.Contains(search))
                || (a.EventType.Contains(search))
                || (a.IpAddress != null && a.IpAddress.Contains(search))
            );
        }

        return query;
    }

    private static IQueryable<AuditLog> ApplyTenantScope(
        IQueryable<AuditLog> query,
        IReadOnlyList<Guid>? tenantIds
    )
    {
        if (tenantIds == null)
            return query.Where(a => a.TenantId == null); // System user without drill-down sees only platform audit logs

        return query.Where(new AuditByTenantScopeSpec(tenantIds));
    }
}
