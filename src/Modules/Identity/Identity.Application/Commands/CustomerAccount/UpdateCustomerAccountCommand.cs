using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Command payload record used to execute state changes for updating a customer account.
/// </summary>
public sealed record UpdateCustomerAccountCommand(
    string Id,
    string? FirstName,
    string? LastName,
    string? MiddleName,
    DateTime? BirthDate,
    int? Gender,
    string? Country,
    string? Government,
    string? City,
    string? Notes
) : ICommand, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the customer account record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when a customer account is updated.</summary>
    public string[] CachePrefixesToInvalidate => ["CustomerAccount:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "customer_account.updated";
}
