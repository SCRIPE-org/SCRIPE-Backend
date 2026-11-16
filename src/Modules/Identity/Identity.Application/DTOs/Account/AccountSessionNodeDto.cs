namespace Identity.Application.DTOs.Account;

/// <summary>
/// Active or historical session node in /account/sessions.
/// </summary>
/// <param name="SessionId">Unique identifier of the refresh token / session node.</param>
/// <param name="DeviceLabel">Detected device category label.</param>
/// <param name="BrowserFamily">Detected browser family name.</param>
/// <param name="OsFamily">Detected operating system family name.</param>
/// <param name="IpAddress">IP address associated with the session.</param>
/// <param name="GeoLocationLabel">Human-readable geographic origin label.</param>
/// <param name="GeoCountryCode">ISO country code derived from the session IP.</param>
/// <param name="CreatedAtUtc">UTC timestamp when the session was issued.</param>
/// <param name="ExpiresAtUtc">UTC timestamp when the session expires.</param>
/// <param name="IsCurrentSession">Whether this node represents the caller's active session.</param>
/// <param name="RiskLevel">Evaluated risk classification (<c>Low</c>, <c>Medium</c>, <c>High</c>).</param>
public sealed record AccountSessionNodeDto(
    string SessionId,
    string DeviceLabel,
    string BrowserFamily,
    string OsFamily,
    string IpAddress,
    string? GeoLocationLabel,
    string? GeoCountryCode,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    bool IsCurrentSession,
    string RiskLevel
);
