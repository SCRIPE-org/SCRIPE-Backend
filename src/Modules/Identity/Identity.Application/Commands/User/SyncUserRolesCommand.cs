using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.User;

/// <summary>
/// Command payload record used to execute state changes for synchronizing operator role assignments.
/// Protected by strict Sudo step-up elevation (<see cref="ISovereignSudoProtectedCommand"/>).
/// </summary>
public sealed record SyncUserRolesCommand(
    string UserId,
    IReadOnlyList<RoleAssignmentDto> Assignments,
    string? ScopeTenantId = null
) : ICommand<bool>, IInvalidatesCache, IIdempotentCommand, ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when operator roles are synchronized.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["User:", "Roles:", "Permissions:", "AuthorizedNavigation:"];
}
