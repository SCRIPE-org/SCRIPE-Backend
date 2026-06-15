using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Dashboard;


/// <summary>
/// Handler for GetRecentChangesQuery - returns latest entity change events.
/// </summary>
public sealed class GetRecentChangesQueryHandler
    : IRequestHandler<GetRecentChangesQuery, Result<IReadOnlyList<AuditLogListResponse>>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdEncryptionService _idEncryption;

    public GetRecentChangesQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        IIdEncryptionService idEncryption
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _idEncryption = idEncryption;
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
                _idEncryption.Encrypt(a.Id),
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
                a.TenantId.HasValue ? _idEncryption.Encrypt(a.TenantId.Value) : null
            ))
            .ToList();

        return Result.Success<IReadOnlyList<AuditLogListResponse>>(dtos);
    }
}
