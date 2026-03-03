using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Handler for GetDashboardSummaryQuery - returns KPI counts.
/// </summary>
public sealed class GetDashboardSummaryQueryHandler
    : IQueryHandler<GetDashboardSummaryQuery, DashboardSummaryResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly ISubscriptionDashboardProvider _subscriptionDashboard;

    public GetDashboardSummaryQueryHandler(
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        ISubscriptionDashboardProvider subscriptionDashboard
    )
    {
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _subscriptionDashboard = subscriptionDashboard;
    }

    public async Task<Result<DashboardSummaryResponse>> Handle(
        GetDashboardSummaryQuery request,
        CancellationToken ct
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("dashboard.view", ct);

        // ─── Lightweight counts (NO Include, NO entity loading) ──────
        var totalAdmins = await _adminRepository.CountAsync(null, tenantIds, false, ct);
        var activeAdmins = await _adminRepository.CountAsync(true, tenantIds, false, ct);
        var totalUsers = await _userRepository.CountAsync(null, tenantIds, ct);
        var activeUsers = await _userRepository.CountAsync(true, tenantIds, ct);
        var totalTenants = await _tenantRepository.CountAsync(tenantIds, ct);
        var activeTenants = totalTenants; // All non-deleted tenants are active
        var totalRoles = await _roleRepository.CountAsync(tenantIds, ct);

        // Login counts from audit logs
        var loginActivity = await _auditLogRepository.GetLoginActivityAsync(tenantIds, 1, ct);
        var loginsToday = loginActivity.Sum(l => l.SuccessCount);

        var securityEvents = await _auditLogRepository.GetSecurityEventsAsync(tenantIds, 1, ct);
        var failedLogins24h = securityEvents
            .Where(s => s.EventType == AuditEventTypes.LoginFailed)
            .Sum(s => s.Count);

        // ── Subscription KPIs (from Entitlements via Core interface) ──
        var subKpis = await _subscriptionDashboard.GetKpisAsync(ct);

        return new DashboardSummaryResponse(
            TotalAdmins: totalAdmins,
            ActiveAdmins: activeAdmins,
            TotalUsers: totalUsers,
            ActiveUsers: activeUsers,
            TotalTenants: totalTenants,
            ActiveTenants: activeTenants,
            TotalRoles: totalRoles,
            LoginsToday: loginsToday,
            FailedLogins24h: failedLogins24h,
            TotalMrrUsd: subKpis.TotalMrrUsd,
            TotalActiveSubscriptions: subKpis.TotalActiveSubscriptions,
            TrialSubscriptions: subKpis.TrialSubscriptions
        );
    }
}

/// <summary>
/// Handler for GetLoginActivityQuery - returns chart data for login trends.
/// </summary>
public sealed class GetLoginActivityQueryHandler
    : IQueryHandler<GetLoginActivityQuery, IReadOnlyList<LoginActivityPoint>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;

    public GetLoginActivityQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<IReadOnlyList<LoginActivityPoint>>> Handle(
        GetLoginActivityQuery request,
        CancellationToken ct
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("dashboard.view", ct);
        var data = await _auditLogRepository.GetLoginActivityAsync(tenantIds, request.Days, ct);
        return Result.Success(data);
    }
}

/// <summary>
/// Handler for GetRecentChangesQuery - returns latest entity change events.
/// </summary>
public sealed class GetRecentChangesQueryHandler
    : IQueryHandler<GetRecentChangesQuery, IReadOnlyList<AuditLogListResponse>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;

    public GetRecentChangesQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<IReadOnlyList<AuditLogListResponse>>> Handle(
        GetRecentChangesQuery request,
        CancellationToken ct
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("dashboard.view", ct);
        var items = await _auditLogRepository.GetRecentChangesAsync(tenantIds, request.Limit, ct);

        var dtos = items
            .Select(a => new AuditLogListResponse(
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

        return Result.Success<IReadOnlyList<AuditLogListResponse>>(dtos);
    }
}

/// <summary>
/// Handler for GetSecurityEventsQuery - returns security event aggregation.
/// </summary>
public sealed class GetSecurityEventsQueryHandler
    : IQueryHandler<GetSecurityEventsQuery, IReadOnlyList<SecurityEventSummary>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;

    public GetSecurityEventsQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<IReadOnlyList<SecurityEventSummary>>> Handle(
        GetSecurityEventsQuery request,
        CancellationToken ct
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("security.view", ct);
        var data = await _auditLogRepository.GetSecurityEventsAsync(tenantIds, request.Days, ct);
        return Result.Success(data);
    }
}

/// <summary>
/// Handler for GetTopBlockedIPsQuery - returns IPs with most failed login attempts.
/// </summary>
public sealed class GetTopBlockedIPsQueryHandler
    : IQueryHandler<GetTopBlockedIPsQuery, IReadOnlyList<BlockedIPSummary>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;

    public GetTopBlockedIPsQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<IReadOnlyList<BlockedIPSummary>>> Handle(
        GetTopBlockedIPsQuery request,
        CancellationToken ct
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("security.view", ct);
        var data = await _auditLogRepository.GetTopBlockedIPsAsync(
            tenantIds,
            request.Days,
            request.Limit,
            ct
        );
        return Result.Success(data);
    }
}

/// <summary>
/// Handler for GetEventTypeDistributionQuery - returns event type pie chart data.
/// </summary>
public sealed class GetEventTypeDistributionQueryHandler
    : IQueryHandler<GetEventTypeDistributionQuery, IReadOnlyList<EventTypeCount>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;

    public GetEventTypeDistributionQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<IReadOnlyList<EventTypeCount>>> Handle(
        GetEventTypeDistributionQuery request,
        CancellationToken ct
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("dashboard.view", ct);
        var data = await _auditLogRepository.GetEventTypeDistributionAsync(
            tenantIds,
            request.Days,
            ct
        );
        return Result.Success(data);
    }
}
