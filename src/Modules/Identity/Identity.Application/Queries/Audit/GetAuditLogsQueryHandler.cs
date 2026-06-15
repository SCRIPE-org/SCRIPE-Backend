using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using AstraFlow.Mediator;

namespace Identity.Application.Queries.Audit;


/// <summary>
/// Handler for GetAuditLogsQuery - returns paginated, filtered audit logs.
/// </summary>
public sealed class GetAuditLogsQueryHandler
    : IRequestHandler<GetAuditLogsQuery, Result<PagedResult<AuditLogListResponse>>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdEncryptionService _idEncryption;

    public GetAuditLogsQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        IIdEncryptionService idEncryption
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<AuditLogListResponse>>> Handle(
        GetAuditLogsQuery request,
        CancellationToken ct
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.view", ct);

        var filter = new AuditLogFilter
        {
            TenantIds = tenantIds,
            EventType = request.EventType,
            Username = request.Username,
            EntityType = request.EntityType,
            Search = request.Search,
            CorrelationId = request.CorrelationId,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
            IsSuccess = request.IsSuccess,
        };

        var result = await _auditLogRepository.GetPagedAsync(
            filter,
            request.Page,
            request.PageSize,
            ct
        );

        var dtos = result
            .Items.Select(a => new AuditLogListResponse(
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

        return new PagedResult<AuditLogListResponse>(
            dtos,
            result.TotalCount,
            request.Page,
            request.PageSize
        );
    }
}
