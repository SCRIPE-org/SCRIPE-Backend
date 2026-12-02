using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request DTO for user login
/// </summary>
public sealed record LoginRequest(
    [Required] string Username,
    [Required] string Password,
    string? DeviceInfo,
    bool StaySignedIn = false
);
