namespace Identity.Application.DTOs.Account;

/// <summary>
/// Active or historical session node in /account/sessions.
/// </summary>
public sealed record AccountSessionNodeDto(
    string SessionId,
    string DeviceLabel,
    string BrowserFamily,
    string OsFamily,
    string IpAddress,
    string GeoLocationLabel,
    string GeoCountryCode,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    bool IsCurrentSession,
    string RiskLevel
);

/// <summary>
/// Response DTO for Page 3: /account/sessions (Active Workstations & Remote Session Revocation).
/// </summary>
public sealed record AccountSessionsDto(
    int TotalActiveSessions,
    string CurrentSessionId,
    IReadOnlyList<AccountSessionNodeDto> Sessions
);
