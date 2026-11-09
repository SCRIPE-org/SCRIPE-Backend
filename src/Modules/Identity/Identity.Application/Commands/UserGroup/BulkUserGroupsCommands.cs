using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Bulk delete user groups by IDs
/// </summary>
public sealed record BulkDeleteUserGroupsCommand(List<string> Ids, bool CascadeAdmins = false)
    : ICommand<int>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Bulk update user groups status (activate/deactivate) by IDs
/// </summary>
public sealed record BulkUpdateUserGroupsStatusCommand(
    List<string> Ids,
    bool IsActive,
    bool CascadeAdmins = false
) : ICommand<int>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
