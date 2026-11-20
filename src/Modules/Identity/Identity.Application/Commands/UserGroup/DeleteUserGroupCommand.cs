using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Delete a user group (soft delete).
/// </summary>
public sealed record DeleteUserGroupCommand(string Id, bool CascadeAdmins = false)
    : ICommand,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a user group is deleted.</summary>
    public string[] CachePrefixesToInvalidate => ["UserGroup:", "Admin:", "AuthorizedNavigation:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "user_group.deleted";
}
