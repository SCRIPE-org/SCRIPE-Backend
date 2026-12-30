using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Handles dashboard requests for user role assignments that expire soon.
/// </summary>
public sealed class GetExpiringRolesQueryHandler
    : IRequestHandler<GetExpiringRolesQuery, Result<IReadOnlyList<ExpiringRoleAlert>>>
{
    private readonly IUserRepository _userRepository;
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// Creates a handler that reads tenant-scoped role expiration alerts.
    /// </summary>
    public GetExpiringRolesQueryHandler(
        IUserRepository userRepository,
        IDataScopeService dataScopeService
    )
    {
        _userRepository = userRepository;
        _dataScopeService = dataScopeService;
    }

    /// <summary>
    /// Returns active role assignments expiring within the requested number of days.
    /// </summary>
    public async Task<Result<IReadOnlyList<ExpiringRoleAlert>>> Handle(
        GetExpiringRolesQuery request,
        CancellationToken ct
    )
    {
        var withinDays = Math.Clamp(request.WithinDays, 0, 365);
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("dashboard.view", ct);
        var expiringRoles = await _userRepository.GetExpiringRoleAssignmentsAsync(
            tenantIds,
            withinDays,
            ct
        );
        var now = DateTime.UtcNow;

        var alerts = expiringRoles
            .Select(role => new ExpiringRoleAlert(
                role.OperationalUsername,
                role.RoleName,
                role.ExpiresAt,
                Math.Max(0, (int)Math.Ceiling((role.ExpiresAt - now).TotalDays)),
                role.TenantName
            ))
            .ToList();

        return Result.Success<IReadOnlyList<ExpiringRoleAlert>>(alerts);
    }
}
