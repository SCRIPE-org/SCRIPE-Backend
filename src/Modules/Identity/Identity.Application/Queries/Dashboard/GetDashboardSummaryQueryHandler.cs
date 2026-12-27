using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Handler for GetDashboardSummaryQuery - returns KPI counts.
/// </summary>
public sealed class GetDashboardSummaryQueryHandler
    : IRequestHandler<GetDashboardSummaryQuery, Result<DashboardSummaryResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly ISubscriptionDashboardProvider _subscriptionDashboard;

    /// <summary>
    /// Initializes a new instance of <see cref="GetDashboardSummaryQueryHandler"/>.
    /// </summary>
    /// <param name="userRepository">Repository for querying operator entities.</param>
    /// <param name="customerAccountRepository">Repository for querying user entities.</param>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="roleRepository">Repository for querying role and role-permission assignments.</param>
    /// <param name="auditLogRepository">Repository for querying audit log entries.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="subscriptionDashboard">Provider for subscription dashboard metrics and KPI summaries.</param>
    public GetDashboardSummaryQueryHandler(
        IUserRepository userRepository,
        ICustomerAccountRepository customerAccountRepository,
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        ISubscriptionDashboardProvider subscriptionDashboard
    )
    {
        _userRepository = userRepository;
        _customerAccountRepository = customerAccountRepository;
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _subscriptionDashboard = subscriptionDashboard;
    }

    /// <summary>
    /// Handles <see cref="GetDashboardSummaryQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<DashboardSummaryResponse>> Handle(
        GetDashboardSummaryQuery request,
        CancellationToken ct
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("dashboard.view", ct);

        // ─── Lightweight counts (NO Include, NO entity loading) ──────
        var totalUsers = await _userRepository.CountAsync(null, tenantIds, false, ct);
        var activeUsers = await _userRepository.CountAsync(true, tenantIds, false, ct);
        var totalCustomerAccounts = await _customerAccountRepository.CountAsync(null, tenantIds, ct);
        var activeCustomerAccounts = await _customerAccountRepository.CountAsync(true, tenantIds, ct);
        var totalTenants =
            tenantIds == null
                ? await _tenantRepository.CountCustomerTenantsAsync(null, false, ct)
                : await _tenantRepository.CountAsync(tenantIds, ct);
        var activeTenants =
            tenantIds == null
                ? await _tenantRepository.CountCustomerTenantsAsync(null, true, ct)
                : totalTenants; // Scoped workspace count
        var totalRoles = await _roleRepository.CountAsync(tenantIds, ct);

        // Login counts from audit logs
        var loginActivity = await _auditLogRepository.GetLoginActivityAsync(tenantIds, 1, ct);
        var loginsToday = loginActivity.Sum(l => l.SuccessCount);

        var securityEvents = await _auditLogRepository.GetSecurityEventsAsync(tenantIds, 1, ct);
        var failedLogins24h = securityEvents
            .Where(s => s.EventType == AuditEventTypes.LoginFailed)
            .Sum(s => s.Count);

        // ── Subscription KPIs (from Entitlements via Core interface) ──
        var subKpis = await _subscriptionDashboard.GetKpisAsync(tenantIds, ct);

        return new DashboardSummaryResponse(
            TotalUsers: totalUsers,
            ActiveUsers: activeUsers,
            TotalCustomerAccounts: totalCustomerAccounts,
            ActiveCustomerAccounts: activeCustomerAccounts,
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
