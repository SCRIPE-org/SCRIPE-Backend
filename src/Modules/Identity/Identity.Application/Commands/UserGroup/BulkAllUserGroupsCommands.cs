using Identity.Application.DTOs.UserGroup;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Bulk delete all user groups matching filter
/// </summary>
public sealed record BulkDeleteAllUserGroupsCommand(
    BulkUserGroupsFilterRequest Filter,
    bool CascadeAdmins = false
) : ICommand<int>;

/// <summary>
/// Bulk update status of all user groups matching filter
/// </summary>
public sealed record BulkUpdateAllUserGroupsStatusCommand(
    BulkUserGroupsFilterRequest Filter,
    bool IsActive,
    bool CascadeAdmins = false
) : ICommand<int>;
