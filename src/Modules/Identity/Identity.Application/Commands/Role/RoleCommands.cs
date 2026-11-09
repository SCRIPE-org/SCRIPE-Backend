using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Update role command — invalidates role cache
/// </summary>
public sealed record UpdateRoleCommand(
    string Id,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    int Priority
) : ICommand, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Roles:"];
    public string WebhookEventType => "role.updated";
}

/// <summary>
/// Delete role command — invalidates role cache
/// </summary>
/// <param name="Id">Encrypted role ID to delete</param>
/// <param name="FallbackRoleId">Optional encrypted role ID to transfer admins to before deletion</param>
/// <summary>
/// Represents the DeleteRoleCommand type.
/// </summary>
public sealed record DeleteRoleCommand(string Id, string? FallbackRoleId = null)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Roles:"];
    public string WebhookEventType => "role.deleted";
}

/// <summary>
/// Remove permission from role command — invalidates role cache
/// </summary>
public sealed record RemovePermissionFromRoleCommand(string RoleId, string PermissionId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Roles:"];
}
