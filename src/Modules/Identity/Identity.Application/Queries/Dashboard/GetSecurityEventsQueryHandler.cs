using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Dashboard;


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
