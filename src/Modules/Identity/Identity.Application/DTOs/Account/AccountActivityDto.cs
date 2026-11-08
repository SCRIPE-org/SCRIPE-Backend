namespace Identity.Application.DTOs.Account;

/// <summary>
/// Immutable personal audit log record in /account/activity.
/// </summary>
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

/// <summary>
/// Response DTO for Page 4: /account/activity (SOC2 Personal Audit Log & Forensic Payload Drawer).
/// </summary>
public sealed record AccountActivityDto(
    int TotalEntries,
    int SecurityEventsCount,
    int MutationEventsCount,
    IReadOnlyList<AccountAuditEntryDto> Entries
);
