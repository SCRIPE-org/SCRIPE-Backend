using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Service coordinating account setup tokens, cooldown enforcement, rate limiting, and email dispatch.
/// </summary>
public interface IAccountSetupService
{
    /// <summary>
    /// Evaluates rate limits and cooldowns, generates a fresh setup token, and dispatches an activation email.
    /// </summary>
    Task<AccountSetupResendResult> ResendSetupEmailAsync(
        global::Identity.Domain.Entities.User admin,
        CancellationToken ct = default
    );
}
