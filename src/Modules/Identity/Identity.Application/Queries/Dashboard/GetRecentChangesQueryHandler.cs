using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Dashboard;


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
