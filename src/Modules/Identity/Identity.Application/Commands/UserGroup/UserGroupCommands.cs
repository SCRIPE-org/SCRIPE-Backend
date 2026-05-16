using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;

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
) : IRequest<Result<string>>, IRequireFeature, IWebhookEmitter
{
    public string RequiredFeatureName => "Identity.UserGroups.Enabled";
    public string WebhookEventType => "user_group.created";
}

/// <summary>
/// Create a user group for the current user's tenant
/// </summary>
public sealed record CreateUserGroupForMyTenantCommand(
    string NameEn,
    string NameAr,
    string Code,
    string? DescriptionEn,
    string? DescriptionAr,
    IReadOnlyList<string> RoleIds
) : IRequest<Result<string>>, IRequireFeature, IWebhookEmitter
{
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
) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "user_group.updated";
}

/// <summary>
/// Delete a user group (soft delete)
/// </summary>
public sealed record DeleteUserGroupCommand(string Id, bool CascadeAdmins = false) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "user_group.deleted";
}

/// <summary>
/// Add members (admins) to a user group
/// </summary>
public sealed record AddMembersToGroupCommand(string GroupId, IReadOnlyList<string> AdminIds)
    : IRequest<Result>;

/// <summary>
/// Remove a member (admin) from a user group
/// </summary>
public sealed record RemoveMemberFromGroupCommand(string GroupId, string AdminId) : IRequest<Result>;

/// <summary>
/// Set roles for a user group (nuke-and-pave)
/// </summary>
public sealed record SetGroupRolesCommand(string GroupId, IReadOnlyList<string> RoleIds) : IRequest<Result>;

/// <summary>
/// Set restrictions for a user group (nuke-and-pave)
/// </summary>
public sealed record SetGroupRestrictionsCommand(
    string GroupId,
    IReadOnlyList<GroupRestrictionInput> Restrictions
) : IRequest<Result>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.UserGroups.Restrictions.Enabled";
}

/// <summary>
/// Input DTO for a single group restriction
/// </summary>
public sealed record GroupRestrictionInput(
    string PermissionCode,
    IReadOnlyList<string> RestrictedFields
);
