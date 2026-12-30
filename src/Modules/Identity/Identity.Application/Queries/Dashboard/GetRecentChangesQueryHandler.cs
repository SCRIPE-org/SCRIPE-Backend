using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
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

    /// <summary>
    /// Initializes a new instance of <see cref="GetRecentChangesQueryHandler"/>.
    /// </summary>
    /// <param name="auditLogRepository">Repository for querying audit log entries.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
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

    /// <summary>
    /// Handles <see cref="GetRecentChangesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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
                a.IsOperationalUser,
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
