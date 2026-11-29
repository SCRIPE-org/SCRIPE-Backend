using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Update an existing user group.
/// </summary>
public sealed record UpdateUserGroupCommand(
    string Id,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    IReadOnlyList<string> RoleIds,
    bool IsActive
) : ICommand, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the user group.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when a user group is updated.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["UserGroup:", "Admin:", "AuthorizedNavigation:", "Permissions:", "Roles:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "user_group.updated";
}
