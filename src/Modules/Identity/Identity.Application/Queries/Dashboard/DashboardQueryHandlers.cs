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

    public GetDashboardSummaryQueryHandler(
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<DashboardSummaryResponse>> Handle(
        GetDashboardSummaryQuery request,
        CancellationToken ct
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("dashboard.view", ct);

        // Get counts from repositories — they return (Items, TotalCount) tuples
        var admins = await _adminRepository.GetPagedAsync(1, 1, null, null, tenantIds, false, ct);
        var activeAdmins = await _adminRepository.GetPagedAsync(
            1,
            1,
            null,
            true,
            tenantIds,
            false,
            ct
        );
        var users = await _userRepository.GetPagedAsync(1, 1, null, null, tenantIds, ct);
        var activeUsers = await _userRepository.GetPagedAsync(1, 1, null, true, tenantIds, ct);

        // Tenant count: use GetPagedAsync for counting
        var tenantsResult = await _tenantRepository.GetPagedAsync(1, 1, null, null, tenantIds, ct);
        var tenantCount = tenantsResult.TotalCount;
        var activeTenants = tenantCount; // All non-deleted tenants are active

        // Role count: IRoleRepository.GetPagedAsync(page, pageSize, tenantId?, search?, accessibleTenantIds?, ct)
        var roles = await _roleRepository.GetPagedAsync(1, 1, null, null, tenantIds, ct);

        // Login counts from audit logs
        var loginActivity = await _auditLogRepository.GetLoginActivityAsync(tenantIds, 1, ct);
        var loginsToday = loginActivity.Sum(l => l.SuccessCount);

        var securityEvents = await _auditLogRepository.GetSecurityEventsAsync(tenantIds, 1, ct);
        var failedLogins24h = securityEvents
            .Where(s => s.EventType == AuditEventTypes.LoginFailed)
            .Sum(s => s.Count);

        return new DashboardSummaryResponse(
            TotalAdmins: admins.TotalCount,
            ActiveAdmins: activeAdmins.TotalCount,
            TotalUsers: users.TotalCount,
            ActiveUsers: activeUsers.TotalCount,
            TotalTenants: tenantCount,
            ActiveTenants: activeTenants,
            TotalRoles: roles.TotalCount,
            LoginsToday: loginsToday,
            FailedLogins24h: failedLogins24h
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
