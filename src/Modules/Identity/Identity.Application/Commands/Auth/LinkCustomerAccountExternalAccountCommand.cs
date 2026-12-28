using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to link an external identity provider to a customer account.
/// </summary>
public sealed record LinkCustomerAccountExternalAccountCommand(
    Guid CustomerAccountId,
    Guid IdentityProviderId,
    string ProviderName,
    string ProviderKey,
    string? Email,
    string? DisplayName,
    string? IdempotencyKey = null
) : ICommand<LinkedExternalLoginDto>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);

    /// <summary>Gets the cache key prefixes invalidated when an external login for a customer account is linked.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "CustomerAccount:"];
}
