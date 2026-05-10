using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Dashboard;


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
