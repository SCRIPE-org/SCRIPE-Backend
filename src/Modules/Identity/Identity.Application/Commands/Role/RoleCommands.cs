using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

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
) : IRequest<Result>, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Roles:"];
    public string WebhookEventType => "role.updated";
}

/// <summary>
/// Delete role command — invalidates role cache
/// </summary>
/// <param name="Id">Encrypted role ID to delete</param>
/// <param name="FallbackRoleId">Optional encrypted role ID to transfer admins to before deletion</param>
public sealed record DeleteRoleCommand(string Id, string? FallbackRoleId = null)
    : IRequest<Result>,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Roles:"];
    public string WebhookEventType => "role.deleted";
}

/// <summary>
/// Remove permission from role command — invalidates role cache
/// </summary>
public sealed record RemovePermissionFromRoleCommand(string RoleId, string PermissionId)
    : IRequest<Result>,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Roles:"];
}
