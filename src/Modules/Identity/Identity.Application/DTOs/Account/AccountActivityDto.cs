namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 4: /account/activity (SOC2 Personal Audit Log &amp; Forensic Payload Drawer).
/// </summary>
/// <param name="TotalEntries">Total number of entries returned in the current slice.</param>
/// <param name="SecurityEventsCount">Number of security-category events in the slice.</param>
/// <param name="MutationEventsCount">Number of mutation-category events in the slice.</param>
/// <param name="Entries">Chronologically ordered audit log entries.</param>
/// <param name="Page">1-based page number of the returned slice.</param>
/// <param name="PageSize">Bounded page size requested (1-100).</param>
/// <param name="TotalCount">Total matching audit log entries across all pages.</param>
/// <param name="HasMore">Whether additional pages follow this slice.</param>
public sealed record AccountActivityDto(
    int TotalEntries,
    int SecurityEventsCount,
    int MutationEventsCount,
    IReadOnlyList<AccountAuditEntryDto> Entries,
    int Page = 1,
    int PageSize = 50,
    int TotalCount = 0,
    bool HasMore = false
);
