using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Activate/deactivate admin command.
/// </summary>
public sealed record SetAdminActiveCommand(string Id, bool IsActive)
    : ICommand,
        IWebhookEmitterDynamic,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the optimistic concurrency token for the administrator record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an administrator active state changes.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Admin:", "AccountDossier:", "AuthorizedNavigation:"];

    /// <summary>Resolves the webhook event type for activation vs deactivation.</summary>
    public string ResolveWebhookEventType() => IsActive ? "admin.unblocked" : "admin.blocked";
}
