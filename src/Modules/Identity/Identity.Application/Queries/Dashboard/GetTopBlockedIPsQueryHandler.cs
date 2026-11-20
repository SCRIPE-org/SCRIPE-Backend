using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Handler for GetTopBlockedIPsQuery - returns IPs with most failed login attempts.
/// </summary>
public sealed class GetTopBlockedIPsQueryHandler
    : IRequestHandler<GetTopBlockedIPsQuery, Result<IReadOnlyList<BlockedIPSummary>>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTopBlockedIPsQueryHandler"/>.
    /// </summary>
    /// <param name="auditLogRepository">Repository for querying audit log entries.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    public GetTopBlockedIPsQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    /// <summary>
    /// Handles <see cref="GetTopBlockedIPsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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
