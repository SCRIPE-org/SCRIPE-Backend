using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to enable two-factor authentication for a customer account.
/// </summary>
public sealed record EnableCustomerAccount2FACommand(Guid CustomerAccountId)
    : ICommand<Enable2FAResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when customer account 2FA setup is initiated.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "CustomerAccount:"];
}
