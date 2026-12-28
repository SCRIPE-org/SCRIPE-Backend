using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to unlink an external identity provider from a customer account.
/// </summary>
public sealed record UnlinkCustomerAccountExternalAccountCommand(
    Guid CustomerAccountId,
    Guid ExternalLoginId
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an external login for a customer account is unlinked.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "CustomerAccount:"];
}
