using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Result of an account setup email resend attempt.
/// </summary>
public sealed record AccountSetupResendResult(
    bool Success,
    bool EmailSent,
    string MaskedEmail,
    int? CooldownRemainingSeconds,
    string Message
);

/// <summary>
/// Service coordinating account setup tokens, cooldown enforcement, rate limiting, and email dispatch.
/// </summary>
public interface IAccountSetupService
{
    /// <summary>
    /// Evaluates rate limits and cooldowns, generates a fresh setup token, and dispatches an activation email.
    /// </summary>
    Task<AccountSetupResendResult> ResendSetupEmailAsync(
        Admin admin,
        CancellationToken ct = default
    );
}
