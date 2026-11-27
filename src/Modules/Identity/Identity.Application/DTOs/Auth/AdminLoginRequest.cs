using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request DTO for admin login
/// </summary>
/// <param name="Identifier">Username or email address for authentication.</param>
/// <param name="Password">Plaintext initial password (used when SendSetupEmail is false).</param>
/// <param name="TenantId">Encrypted tenant identifier, or null for platform administrators.</param>
/// <param name="DeviceInfo">Optional client device and browser fingerprint descriptor.</param>
/// <param name="IsPlatformAdmin">Set to true when the user explicitly selects the Platform Administration workspace from the multi-workspace picker. Prevents workspace discovery loop.</param>
/// <param name="StaySignedIn">Whether to issue a persistent 7-day refresh cookie instead of a session cookie.</param>
/// <param name="BreakGlass">Explicit break-glass emergency local login flag for eligible tenant owners when the workspace enforces SsoOnly.</param>
public sealed record AdminLoginRequest(
    [Required] string Identifier,
    [Required] string Password,
    string? TenantId,
    string? DeviceInfo,
    bool IsPlatformAdmin = false,
    bool StaySignedIn = false,
    bool BreakGlass = false
);
