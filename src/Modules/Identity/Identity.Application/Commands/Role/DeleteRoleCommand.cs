using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Delete role command — invalidates role cache.
/// </summary>
/// <param name="Id">Encrypted role ID to delete.</param>
/// <param name="FallbackRoleId">Optional encrypted role ID to transfer admins to before deletion.</param>
public sealed record DeleteRoleCommand(string Id, string? FallbackRoleId = null)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a role is deleted.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Roles:", "Permissions:", "AuthorizedNavigation:", "Admin:", "UserGroup:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "role.deleted";
}
