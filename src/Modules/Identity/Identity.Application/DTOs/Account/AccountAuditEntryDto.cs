namespace Identity.Application.DTOs.Account;

/// <summary>
/// Immutable personal audit log record in /account/activity.
/// </summary>
/// <param name="Id">Unique audit log entry identifier.</param>
/// <param name="EventType">Security or audit event type name.</param>
/// <param name="Category">High-level event category (<c>Security</c>, <c>Mutation</c>, or <c>Access</c>).</param>
/// <param name="Outcome">Recorded event outcome (<c>Success</c>, <c>Blocked</c>, or <c>Failure</c>).</param>
/// <param name="Endpoint">HTTP endpoint path invoked, if applicable.</param>
/// <param name="HttpMethod">HTTP request method, if applicable.</param>
/// <param name="StatusCode">HTTP response status code, if recorded.</param>
/// <param name="IpAddress">Source IP address captured with the event.</param>
/// <param name="UserAgent">Client user-agent string, if captured.</param>
/// <param name="CorrelationId">Distributed correlation identifier.</param>
/// <param name="TimestampUtc">UTC timestamp when the event occurred.</param>
/// <param name="IntegrityHash">Tamper-evident hash digest computed for the audit entry.</param>
/// <param name="DetailsJson">Optional structured JSON forensic payload.</param>
public sealed record AccountAuditEntryDto(
    string Id,
    string EventType,
    string Category,
    string Outcome,
    string? Endpoint,
    string? HttpMethod,
    int? StatusCode,
    string? IpAddress,
    string? UserAgent,
    string? CorrelationId,
    DateTime TimestampUtc,
    string IntegrityHash,
    string? DetailsJson
);
