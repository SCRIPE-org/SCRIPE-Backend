using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Identity.Application.Queries.Audit;


/// <summary>
/// Handler for GetAuditLogDetailQuery - returns full audit entry with old/new values.
/// </summary>
public sealed class GetAuditLogDetailQueryHandler
    : IQueryHandler<GetAuditLogDetailQuery, AuditLogDetailResponse>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;

    public GetAuditLogDetailQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
    }

    public async Task<Result<AuditLogDetailResponse>> Handle(
        GetAuditLogDetailQuery request,
        CancellationToken ct
    )
    {
        var entry = await _auditLogRepository.GetByIdAsync(request.Id, ct);
        if (entry == null)
            return Result.Failure<AuditLogDetailResponse>(
                new Error("AuditLog.NotFound", "Audit log entry not found.")
            );

        // Verify tenant scope: user can only view logs they have access to
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.view", ct);
        if (
            tenantIds != null
            && entry.TenantId.HasValue
            && !tenantIds.Contains(entry.TenantId.Value)
        )
            return Result.Failure<AuditLogDetailResponse>(
                new Error(
                    "AuditLog.AccessDenied",
                    "You do not have access to this audit log entry."
                )
            );

        return new AuditLogDetailResponse(
            entry.Id,
            entry.EventType,
            entry.HttpMethod,
            entry.Endpoint,
            entry.EntityType,
            entry.EntityId,
            entry.OldValues,
            entry.NewValues,
            entry.ChangedProperties,
            entry.Username,
            entry.UserId,
            entry.IsAdmin,
            entry.IpAddress,
            entry.UserAgent,
            entry.CorrelationId,
            entry.StatusCode,
            entry.DurationMs,
            entry.IsSuccess,
            entry.ErrorMessage,
            entry.Timestamp,
            entry.Metadata,
            entry.TenantId
        );
    }
}
