namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 3: /account/sessions (Active Workstations &amp; Remote Session Revocation).
/// </summary>
/// <param name="TotalActiveSessions">Total number of active sessions.</param>
/// <param name="CurrentSessionId">Identifier of the caller's current session.</param>
/// <param name="Sessions">Collection of active session nodes.</param>
public sealed record AccountSessionsDto(
    int TotalActiveSessions,
    string CurrentSessionId,
    IReadOnlyList<AccountSessionNodeDto> Sessions
);
