using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to send/resend email verification OTP.
/// </summary>
public sealed record SendEmailVerificationRequest([Required] [EmailAddress] string Email);

/// <summary>
/// Optional request body for sending an administrator account dossier verification OTP
/// (either to verify the current email address, support a username change, or validate a new target email).
/// </summary>
public sealed record SendAccountDossierVerificationRequest(
    [MaxLength(200)] string? TargetEmail = null,
    [MaxLength(32)] string? Mode = null,
    [MaxLength(200)] string? Email = null
);
