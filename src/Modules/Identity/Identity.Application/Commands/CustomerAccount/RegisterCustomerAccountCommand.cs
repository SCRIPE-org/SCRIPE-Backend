using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Registers a customer account.
/// </summary>
public sealed record RegisterCustomerAccountCommand(
    string Username,
    string Password,
    string? Email,
    string? PhoneNumber,
    string TenantCode
)
    : ICommand<TokenResponse>,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a customer account is registered.</summary>
    public string[] CachePrefixesToInvalidate => ["CustomerAccount:", "Auth:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "customer_account.created";
}
