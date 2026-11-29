namespace API.Controllers;

/// <summary>
/// Request DTO for verifying a passwordless magic-link token.
/// </summary>
/// <param name="Token">Raw single-use token from the e-mailed link.</param>
/// <param name="TenantId">Encrypted tenant id of the chosen workspace (empty = platform / discovery).</param>
/// <param name="DeviceInfo">Optional client device description.</param>
/// <param name="StaySignedIn">When true a persistent 7-day refresh cookie is issued (default false = 24 h session).</param>
/// <param name="IsPlatformAdmin">When true (and <paramref name="TenantId"/> is empty), selects the platform workspace from a multi-workspace picker.</param>
public sealed record MagicLinkVerifyBody(
    string Token,
    string? TenantId = null,
    string? DeviceInfo = null,
    bool StaySignedIn = false,
    bool IsPlatformAdmin = false
);
