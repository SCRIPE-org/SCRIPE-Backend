using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Request payload for PUT /api/v1/account/security.
/// Supports Sudo elevation, CIDR allowlist updates, and Emergency Account Lockdown.
/// </summary>
/// <param name="AllowedCidrs">Optional updated list of permitted IPv4/IPv6 CIDR blocks.</param>
/// <param name="ElevateSudo">When <see langword="true"/>, initiates Sudo elevation using <paramref name="StepUpVerificationCode"/>.</param>
/// <param name="StepUpVerificationCode">Authenticator TOTP or verification code for Sudo step-up.</param>
/// <param name="TriggerEmergencyLockdown">When <see langword="true"/>, triggers immediate emergency lockdown and session revocation.</param>
/// <param name="LockdownConfirmationPhrase">Explicit confirmation phrase required to trigger emergency lockdown.</param>
public sealed record UpdateAccountSecurityRequest(
    IReadOnlyList<string>? AllowedCidrs = null,
    bool ElevateSudo = false,
    [MaxLength(128)] string? StepUpVerificationCode = null,
    bool TriggerEmergencyLockdown = false,
    [MaxLength(100)] string? LockdownConfirmationPhrase = null
)
{
    /// <summary>Gets or sets the optimistic concurrency token for the security profile.</summary>
    public byte[]? RowVersion { get; set; }
}
