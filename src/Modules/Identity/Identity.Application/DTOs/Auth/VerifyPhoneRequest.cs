using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to verify phone with OTP code.
/// </summary>
public sealed record VerifyPhoneRequest(
    [Required] [Phone] string PhoneNumber,
    [Required] [StringLength(10, MinimumLength = 4)] string Code,
    string? TenantId = null,
    string? TenantCode = null
);
