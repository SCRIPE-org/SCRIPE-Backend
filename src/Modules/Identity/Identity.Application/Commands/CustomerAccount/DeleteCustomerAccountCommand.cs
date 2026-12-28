using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Command payload record used to execute state changes for deleting a customer account.
/// </summary>
public sealed record DeleteCustomerAccountCommand(string Id)
    : ICommand,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a customer account is deleted.</summary>
    public string[] CachePrefixesToInvalidate => ["CustomerAccount:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "customer_account.deleted";
}
