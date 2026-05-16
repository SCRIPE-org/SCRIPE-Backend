using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Entities;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Get dashboard KPI summary counts.
/// </summary>
public sealed record GetDashboardSummaryQuery() : IRequest<Result<DashboardSummaryResponse>>;

/// <summary>
/// Get login activity chart data (success/failed per day).
/// </summary>
public sealed record GetLoginActivityQuery(int Days = 30)
    : IRequest<Result<IReadOnlyList<LoginActivityPoint>>>;

/// <summary>
/// Get recent entity changes for the activity feed.
/// </summary>
public sealed record GetRecentChangesQuery(int Limit = 10)
    : IRequest<Result<IReadOnlyList<AuditLogListResponse>>>;

/// <summary>
/// Get admin roles expiring within N days.
/// </summary>
public sealed record GetExpiringRolesQuery(int WithinDays = 7)
    : IRequest<Result<IReadOnlyList<ExpiringRoleAlert>>>;

/// <summary>
/// Get security events (failed logins, lockouts, access denied) summary.
/// </summary>
public sealed record GetSecurityEventsQuery(int Days = 7)
    : IRequest<Result<IReadOnlyList<SecurityEventSummary>>>;

/// <summary>
/// Get IPs with most failed login attempts.
/// </summary>
public sealed record GetTopBlockedIPsQuery(int Days = 30, int Limit = 10)
    : IRequest<Result<IReadOnlyList<BlockedIPSummary>>>;

/// <summary>
/// Get event type distribution for pie charts.
/// </summary>
public sealed record GetEventTypeDistributionQuery(int Days = 30)
    : IRequest<Result<IReadOnlyList<EventTypeCount>>>;
