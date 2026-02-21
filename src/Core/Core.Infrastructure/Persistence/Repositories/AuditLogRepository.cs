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
public sealed class AuditLogRepository : IAuditLogRepository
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
        CancellationToken ct = default
    )
    {
        var query = BuildFilteredQuery(filter);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .AsNoTracking()
            .ToListAsync(ct);

        return new PagedResult<AuditLog>(items, totalCount, page, pageSize);
    }

    public async Task<AuditLog?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.AuditLogs.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<IReadOnlyList<LoginActivityPoint>> GetLoginActivityAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        CancellationToken ct = default
    )
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var query = _context
            .AuditLogs.AsNoTracking()
            .Where(new AuditByTimestampSpec(since))
            .Where(new AuditByEventTypeSpec(AuditEventTypes.Login, AuditEventTypes.LoginFailed));

        query = ApplyTenantScope(query, tenantIds);

        // Project to anonymous type first (Oracle EF can translate this)
        var raw = await query
            .GroupBy(a => new { Date = a.Timestamp.Date, a.EventType })
            .Select(g => new
            {
                g.Key.Date,
                g.Key.EventType,
                Count = g.Count(),
            })
            .ToListAsync(ct);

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
        CancellationToken ct = default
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

        // Project to anonymous type first, then materialize (Oracle can't translate record constructors)
        var raw = await query
            .GroupBy(a => a.EventType)
            .Select(g => new
            {
                EventType = g.Key,
                Count = g.Count(),
                LatestOccurrence = g.Max(a => a.Timestamp),
            })
            .OrderByDescending(s => s.Count)
            .ToListAsync(ct);

        return raw.Select(r => new SecurityEventSummary(r.EventType, r.Count, r.LatestOccurrence))
            .ToList();
    }

    public async Task<IReadOnlyList<AuditLog>> GetRecentChangesAsync(
        IReadOnlyList<Guid>? tenantIds,
        int limit = 10,
        CancellationToken ct = default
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

        // Limit to last 30 days to avoid full table scan (was causing 1.4min queries)
        var since = DateTime.UtcNow.AddDays(-30);

        var query = _context
            .AuditLogs.AsNoTracking()
            .Where(new AuditByTimestampSpec(since))
            .Where(new AuditByEventTypeSpec(changeEventTypes));

        query = ApplyTenantScope(query, tenantIds);

        return await query.OrderByDescending(a => a.Timestamp).Take(limit).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<BlockedIPSummary>> GetTopBlockedIPsAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        int limit = 10,
        CancellationToken ct = default
    )
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var query = _context
            .AuditLogs.AsNoTracking()
            .Where(new AuditByTimestampSpec(since))
            .Where(new FailedLoginSpec());

        query = ApplyTenantScope(query, tenantIds);

        // Project to anonymous type first, then materialize (Oracle can't translate record constructors or subqueries in GroupBy)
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
            .ToListAsync(ct);

        // Map to domain records (LastUsername fetched separately if needed, or null for now)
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
        CancellationToken ct = default
    )
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var query = _context.AuditLogs.AsNoTracking().Where(new AuditByTimestampSpec(since));

        query = ApplyTenantScope(query, tenantIds);

        // Project to anonymous type first, then materialize
        var raw = await query
            .GroupBy(a => a.EventType)
            .Select(g => new { EventType = g.Key, Count = g.Count() })
            .OrderByDescending(e => e.Count)
            .ToListAsync(ct);

        return raw.Select(r => new EventTypeCount(r.EventType, r.Count)).ToList();
    }

    public async Task<IReadOnlyList<AuditLog>> GetSecurityEventsForUserAsync(
        Guid userId,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default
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
            .Where(a => a.UserId == userId && securityEventTypes.Contains(a.EventType))
            .OrderByDescending(a => a.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
    }

    // --- Private Helpers ---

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
            return query; // null = no filter (super admin sees all)

        return query.Where(new AuditByTenantScopeSpec(tenantIds));
    }
}
