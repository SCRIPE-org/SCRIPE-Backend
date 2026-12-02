using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Delete admin command (soft delete).
/// </summary>
public sealed record DeleteAdminCommand(string Id)
    : ICommand,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an administrator is deleted.</summary>
    public string[] CachePrefixesToInvalidate =>
        [
            "Admin:",
            "AccountDossier:",
            "UserGroup:",
            "AuthorizedNavigation:",
            "Roles:",
            "Permissions:",
        ];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "admin.deleted";
}
