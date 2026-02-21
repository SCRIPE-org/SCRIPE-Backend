using MediatR;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Bulk delete user groups by IDs
/// </summary>
public record BulkDeleteUserGroupsCommand(List<Guid> Ids) : IRequest<int>;

/// <summary>
/// Bulk update user groups status (activate/deactivate) by IDs
/// </summary>
public record BulkUpdateUserGroupsStatusCommand(List<Guid> Ids, bool IsActive) : IRequest<int>;
