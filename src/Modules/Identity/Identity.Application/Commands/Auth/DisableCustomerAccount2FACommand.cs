using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Disables 2FA for User. Requires current password and (when self-disabling with TOTP enabled) a valid TOTP/backup code.
/// </summary>
public sealed record DisableCustomerAccount2FACommand(
    Guid CustomerAccountId,
    string? Password,
    string? TwoFactorCode = null
) : ICommand<bool>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when user 2FA is disabled.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "CustomerAccount:"];
}
