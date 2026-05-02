using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request DTO for admin login
/// </summary>
public sealed record AdminLoginRequest(
    [Required] string Identifier,
    [Required] string Password,
    string? TenantId,
    string? DeviceInfo,
    /// <summary>
    /// Set to true when the user explicitly selects the Platform Administration
    /// workspace from the multi-workspace picker. Prevents workspace discovery loop.
    /// </summary>
    bool IsPlatformAdmin = false
);
