using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.UserGroup;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Bulk delete all user groups matching filter
/// </summary>
public sealed record BulkDeleteAllUserGroupsCommand(
    BulkUserGroupsFilterRequest Filter,
    bool CascadeAdmins = false
) : ICommand<int>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Bulk update status of all user groups matching filter
/// </summary>
public sealed record BulkUpdateAllUserGroupsStatusCommand(
    BulkUserGroupsFilterRequest Filter,
    bool IsActive,
    bool CascadeAdmins = false
) : ICommand<int>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
