using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Query to get security activity log for the current admin.
/// Returns recent security-relevant events (login, password change, 2FA, session revocation).
/// </summary>
public sealed record GetMySecurityLogQuery(Guid AdminId, int PageSize = 50, int Page = 1)
    : IQuery<IReadOnlyList<SecurityLogEntry>>;

/// <summary>
/// Handler for GetMySecurityLogQuery.
/// Reads from AuditLog filtered by the admin's ID.
/// </summary>
public sealed class GetMySecurityLogQueryHandler
    : IQueryHandler<GetMySecurityLogQuery, IReadOnlyList<SecurityLogEntry>>
{
    private readonly IAuditLogRepository _auditLogRepository;

    public GetMySecurityLogQueryHandler(IAuditLogRepository auditLogRepository)
    {
        _auditLogRepository = auditLogRepository;
    }

    public async Task<Result<IReadOnlyList<SecurityLogEntry>>> Handle(
        GetMySecurityLogQuery request,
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
