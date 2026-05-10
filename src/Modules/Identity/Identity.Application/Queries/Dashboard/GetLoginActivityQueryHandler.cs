using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Dashboard;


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
