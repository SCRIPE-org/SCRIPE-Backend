using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Create a new user group
/// </summary>
public sealed record CreateUserGroupCommand(
    string NameEn,
    string NameAr,
    string Code,
    string? DescriptionEn,
    string? DescriptionAr,
    IReadOnlyList<string> RoleIds,
    Guid? TenantId
) : ICommand<string>, IRequireFeature, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["UserGroup:"];

    public string RequiredFeatureName => "Identity.UserGroups.Enabled";
    public string WebhookEventType => "user_group.created";
}

/// <summary>
/// Create a user group for the current user's tenant
/// </summary>
public sealed record CreateCurrentTenantUserGroupCommand(
    string NameEn,
    string NameAr,
    string Code,
    string? DescriptionEn,
    string? DescriptionAr,
    IReadOnlyList<string> RoleIds
) : ICommand<string>, IRequireFeature, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Identity.UserGroups.Enabled";
    public string WebhookEventType => "user_group.created";
}

/// <summary>
/// Update an existing user group
/// </summary>
public sealed record UpdateUserGroupCommand(
    string Id,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    IReadOnlyList<string> RoleIds,
    bool IsActive
) : ICommand, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string WebhookEventType => "user_group.updated";
}

/// <summary>
/// Delete a user group (soft delete)
/// </summary>
public sealed record DeleteUserGroupCommand(string Id, bool CascadeAdmins = false)
    : ICommand,
        IWebhookEmitter,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string WebhookEventType => "user_group.deleted";
}

/// <summary>
/// Add members (admins) to a user group
/// </summary>
public sealed record AddMembersToGroupCommand(string GroupId, IReadOnlyList<string> AdminIds)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Remove a member (admin) from a user group
/// </summary>
public sealed record RemoveMemberFromGroupCommand(string GroupId, string AdminId)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Set roles for a user group (nuke-and-pave)
/// </summary>
public sealed record SetGroupRolesCommand(string GroupId, IReadOnlyList<string> RoleIds)
    : ICommand,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Set restrictions for a user group (nuke-and-pave)
/// </summary>
public sealed record SetGroupRestrictionsCommand(
    string GroupId,
    IReadOnlyList<GroupRestrictionInput> Restrictions
) : ICommand, IRequireFeature, IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Identity.UserGroups.Restrictions.Enabled";
}

/// <summary>
/// Input DTO for a single group restriction
/// </summary>
public sealed record GroupRestrictionInput(
    string PermissionCode,
    IReadOnlyList<string> RestrictedFields
);
