using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to send/resend email verification OTP.
/// </summary>
public sealed record SendEmailVerificationRequest(
    [Required] [EmailAddress] string Email,
    string? TenantId = null,
    string? TenantCode = null
);
