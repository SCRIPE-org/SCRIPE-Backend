using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Bulk delete user groups by IDs
/// </summary>
public sealed record BulkDeleteUserGroupsCommand(List<string> Ids, bool CascadeAdmins = false)
    : ICommand<int>;

/// <summary>
/// Bulk update user groups status (activate/deactivate) by IDs
/// </summary>
public sealed record BulkUpdateUserGroupsStatusCommand(
    List<string> Ids,
    bool IsActive,
    bool CascadeAdmins = false
) : ICommand<int>;
