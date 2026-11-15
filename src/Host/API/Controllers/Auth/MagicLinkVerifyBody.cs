namespace API.Controllers;

/// <summary>
/// Request DTO for verifying a passwordless magic-link token.
/// </summary>
public sealed record MagicLinkVerifyBody(
    string Token,
    string? TenantId = null,
    string? DeviceInfo = null
);
