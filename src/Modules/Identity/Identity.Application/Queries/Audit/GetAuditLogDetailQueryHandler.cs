using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using AstraFlow.Mediator;

namespace Identity.Application.Queries.Audit;


/// <summary>
/// Handler for GetAuditLogDetailQuery - returns full audit entry with old/new values.
/// </summary>
public sealed class GetAuditLogDetailQueryHandler
    : IRequestHandler<GetAuditLogDetailQuery, Result<AuditLogDetailResponse>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetAuditLogDetailQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<AuditLogDetailResponse>> Handle(
        GetAuditLogDetailQuery request,
        CancellationToken ct
    )
    {
        var entry = await _auditLogRepository.GetByIdAsync(request.Id, ct);
        if (entry == null)
            return Result.Failure<AuditLogDetailResponse>(
                Error.NotFound("AuditLog.NotFound", "Audit log entry not found.")
            );

        // Verify tenant scope: user can only view logs they have access to
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.view", ct);
        if (
            tenantIds != null
            && entry.TenantId.HasValue
            && !tenantIds.Contains(entry.TenantId.Value)
        )
            return Result.Failure<AuditLogDetailResponse>(
                Error.Forbidden(
                    "AuditLog.AccessDenied",
                    "You do not have access to this audit log entry."
                )
            );

        return new AuditLogDetailResponse(
            _idEncryption.Encrypt(entry.Id),
            entry.EventType,
            entry.HttpMethod,
            entry.Endpoint,
            entry.EntityType,
            entry.EntityId,
            entry.OldValues,
            entry.NewValues,
            entry.ChangedProperties,
            entry.Username,
            entry.UserId.HasValue ? _idEncryption.Encrypt(entry.UserId.Value) : null,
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
            entry.TenantId.HasValue ? _idEncryption.Encrypt(entry.TenantId.Value) : null
        );
    }
}
