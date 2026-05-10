using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Dashboard;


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
