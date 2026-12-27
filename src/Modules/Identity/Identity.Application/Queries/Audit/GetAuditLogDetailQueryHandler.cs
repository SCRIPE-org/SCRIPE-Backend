using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;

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

    /// <summary>
    /// Initializes a new instance of <see cref="GetAuditLogDetailQueryHandler"/>.
    /// </summary>
    /// <param name="auditLogRepository">Repository for querying audit log entries.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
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

    /// <summary>
    /// Handles <see cref="GetAuditLogDetailQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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

        // Match the repository's audit scope semantics: a tenant-bounded caller can see
        // only logs belonging to an allowed tenant, while a platform-scoped caller can
        // see only platform-owned logs (TenantId == null). The repository query filter
        // currently enforces the same distinction, but keep it explicit here so the
        // application authorization contract remains enforced if persistence behavior changes.
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.view", ct);
        var isWithinScope = tenantIds is null
            ? !entry.TenantId.HasValue
            : entry.TenantId.HasValue && tenantIds.Contains(entry.TenantId.Value);
        if (!isWithinScope)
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
            entry.IsOperationalUser,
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
