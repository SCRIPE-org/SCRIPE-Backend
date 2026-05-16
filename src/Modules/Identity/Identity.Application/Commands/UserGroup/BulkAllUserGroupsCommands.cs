using Identity.Application.DTOs.UserGroup;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Bulk delete all user groups matching filter
/// </summary>
public record BulkDeleteAllUserGroupsCommand(
    BulkUserGroupsFilterRequest Filter,
    bool CascadeAdmins = false
) : IRequest<Result<int>>;

/// <summary>
/// Bulk update status of all user groups matching filter
/// </summary>
public record BulkUpdateAllUserGroupsStatusCommand(
    BulkUserGroupsFilterRequest Filter,
    bool IsActive,
    bool CascadeAdmins = false
) : IRequest<Result<int>>;
