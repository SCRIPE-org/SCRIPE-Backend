using Identity.Application.DTOs.UserGroup;
using MediatR;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Bulk delete all user groups matching filter
/// </summary>
public record BulkDeleteAllUserGroupsCommand(
    BulkUserGroupsFilterRequest Filter,
    bool CascadeAdmins = false
) : IRequest<int>;

/// <summary>
/// Bulk update status of all user groups matching filter
/// </summary>
public record BulkUpdateAllUserGroupsStatusCommand(
    BulkUserGroupsFilterRequest Filter,
    bool IsActive,
    bool CascadeAdmins = false
) : IRequest<int>;
