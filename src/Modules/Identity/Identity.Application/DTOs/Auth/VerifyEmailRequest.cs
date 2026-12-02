using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to verify email with OTP code.
/// </summary>
public sealed record VerifyEmailRequest(
    [Required] [EmailAddress] string Email,
    [Required] [StringLength(10, MinimumLength = 4)] string Code,
    string? TenantId = null,
    string? TenantCode = null
);
