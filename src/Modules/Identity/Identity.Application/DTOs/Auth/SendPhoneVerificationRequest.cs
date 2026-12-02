using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to send/resend phone verification OTP.
/// </summary>
public sealed record SendPhoneVerificationRequest(
    [Required] [Phone] string PhoneNumber,
    string? TenantId = null,
    string? TenantCode = null
);
