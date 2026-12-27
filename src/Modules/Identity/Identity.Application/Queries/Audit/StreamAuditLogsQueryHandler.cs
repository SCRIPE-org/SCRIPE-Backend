using System.Runtime.CompilerServices;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.DTOs;

namespace Identity.Application.Queries.Audit;

/// <summary>
/// Streams audit log entries matching the filter criteria.
/// Uses AstraFlow.Mediator <see cref="IStreamRequestHandler{TRequest,TResponse}"/>.
///
/// <para>
/// Each yielded item is projected directly from the repository's async enumerable —
/// no intermediate list collection. The <see cref="StreamLoggingBehavior{TRequest,TResponse}"/>
/// wraps this handler to count items and log duration automatically.
/// </para>
/// </summary>
public sealed class StreamAuditLogsQueryHandler
    : IStreamRequestHandler<StreamAuditLogsQuery, AuditLogListResponse>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of <see cref="StreamAuditLogsQueryHandler"/>.
    /// </summary>
    /// <param name="auditLogRepository">Repository for querying audit log entries.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    public StreamAuditLogsQueryHandler(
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
    /// Handles <see cref="StreamAuditLogsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
    /// <returns>An asynchronous stream of matching items.</returns>
    public async IAsyncEnumerable<AuditLogListResponse> Handle(
        StreamAuditLogsQuery request,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "audit.view",
            cancellationToken
        );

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

        await foreach (var entry in _auditLogRepository.StreamAsync(filter, cancellationToken))
        {
            yield return new AuditLogListResponse(
                _idEncryption.Encrypt(entry.Id),
                entry.EventType,
                entry.HttpMethod,
                entry.Endpoint,
                entry.EntityType,
                entry.EntityId,
                entry.Username,
                entry.IsOperationalUser,
                entry.IpAddress,
                entry.IsSuccess,
                entry.ErrorMessage,
                entry.Timestamp,
                entry.TenantId.HasValue ? _idEncryption.Encrypt(entry.TenantId.Value) : null
            );
        }
    }
}
