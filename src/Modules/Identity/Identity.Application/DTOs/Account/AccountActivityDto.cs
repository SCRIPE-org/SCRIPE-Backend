namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 4: /account/activity (SOC2 Personal Audit Log &amp; Forensic Payload Drawer).
/// </summary>
/// <param name="TotalEntries">Total number of entries returned in the current slice.</param>
/// <param name="SecurityEventsCount">Number of security-category events in the slice.</param>
/// <param name="MutationEventsCount">Number of mutation-category events in the slice.</param>
/// <param name="Entries">Chronologically ordered audit log entries.</param>
public sealed record AccountActivityDto(
    int TotalEntries,
    int SecurityEventsCount,
    int MutationEventsCount,
    IReadOnlyList<AccountAuditEntryDto> Entries
);
