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

        // â”€â”€â”€ Lightweight counts (NO Include, NO entity loading) â”€â”€â”€â”€â”€â”€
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

        // â”€â”€ Subscription KPIs (from Entitlements via Core interface) â”€â”€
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
