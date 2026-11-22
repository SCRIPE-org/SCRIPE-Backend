using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Handler for GetSecurityEventsQuery - returns security event aggregation.
/// </summary>
public sealed class GetSecurityEventsQueryHandler
    : IRequestHandler<GetSecurityEventsQuery, Result<IReadOnlyList<SecurityEventSummary>>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// Initializes a new instance of <see cref="GetSecurityEventsQueryHandler"/>.
    /// </summary>
    /// <param name="auditLogRepository">Repository for querying audit log entries.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    public GetSecurityEventsQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    /// <summary>
    /// Handles <see cref="GetSecurityEventsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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
