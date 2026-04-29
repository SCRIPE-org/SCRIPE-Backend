using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request DTO for admin login
/// </summary>
public sealed record AdminLoginRequest(
    [Required] string Identifier,
    [Required] string Password,
    string? TenantId,
    string? DeviceInfo
);
