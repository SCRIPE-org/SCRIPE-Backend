using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to initiate password reset via email OTP.
/// </summary>
public sealed record RequestPasswordResetRequest(
    [Required] [EmailAddress] string Email,
    string? TenantId = null,
    string? TenantCode = null
);
