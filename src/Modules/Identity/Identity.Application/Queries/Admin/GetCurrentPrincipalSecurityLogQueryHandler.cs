using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for GetCurrentPrincipalSecurityLogQuery.
/// Reads from AuditLog filtered by the admin's ID.
/// </summary>
public sealed class GetCurrentPrincipalSecurityLogQueryHandler
    : IRequestHandler<
        GetCurrentPrincipalSecurityLogQuery,
        Result<IReadOnlyList<SecurityLogEntry>>
    >
{
    private readonly IAuditLogRepository _auditLogRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentPrincipalSecurityLogQueryHandler"/>.
    /// </summary>
    /// <param name="auditLogRepository">Repository for querying audit log entries.</param>
    public GetCurrentPrincipalSecurityLogQueryHandler(IAuditLogRepository auditLogRepository)
    {
        _auditLogRepository = auditLogRepository;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentPrincipalSecurityLogQuery"/> and returns the query result.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution output.</returns>
    public async Task<Result<IReadOnlyList<SecurityLogEntry>>> Handle(
        GetCurrentPrincipalSecurityLogQuery request,
        CancellationToken ct
    )
    {
        // Get audit logs for this admin (security events only)
        var logs = await _auditLogRepository.GetSecurityEventsForUserAsync(
            request.AdminId,
            request.Page,
            request.PageSize,
            ct
        );

        var entries = logs.Select(log => new SecurityLogEntry(
                log.EventType ?? "Unknown",
                log.NewValues,
                log.IpAddress,
                log.UserAgent,
                log.Timestamp
            ))
            .ToList();

        return Result.Success<IReadOnlyList<SecurityLogEntry>>(entries);
    }
}
