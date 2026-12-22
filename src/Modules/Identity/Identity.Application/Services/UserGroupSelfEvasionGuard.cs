using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Prevents non-protected administrators from evading active <see cref="UserGroupRestriction"/>
/// caps by mutating restrictions, removing themselves, deactivating, deleting, or bulk-operating
/// on user groups to which they actively belong.
/// </summary>
internal static class UserGroupSelfEvasionGuard
{
    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="group"/> has at least one non-deleted
    /// field-level restriction entry.
    /// </summary>
    internal static bool HasActiveRestrictions(UserGroup? group) =>
        group?.UserGroupRestrictions.Any(static restriction => !restriction.IsDeleted) == true;

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="currentUser"/> is a non-protected caller
    /// holding an active (non-deleted) membership in <paramref name="group"/>.
    /// </summary>
    internal static bool IsCallerActiveMember(UserGroup? group, ICurrentUser currentUser)
    {
        if (
            group is null
            || AccountScopePolicyHelper.IsSystemProtectedAdmin(currentUser)
            || currentUser.Id is not Guid callerId
            || callerId == Guid.Empty
        )
        {
            return false;
        }

        return group.UserGroupMemberships.Any(membership =>
            !membership.IsDeleted && membership.UserId == callerId
        );
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="currentUser"/> is a non-protected active
    /// member of <paramref name="group"/> and <paramref name="group"/> carries active restrictions.
    /// </summary>
    internal static bool IsSelfRestrictingGroup(UserGroup? group, ICurrentUser currentUser) =>
        IsCallerActiveMember(group, currentUser) && HasActiveRestrictions(group);

    /// <summary>
    /// Refuses group restriction edits when a non-protected caller is an active member of the group.
    /// </summary>
    internal static Result EnsureCallerCannotMutateOwnRestrictions(
        UserGroup? group,
        ICurrentUser currentUser,
        ILocalizer localizer
    ) =>
        IsCallerActiveMember(group, currentUser)
            ? AccountScopePolicyHelper.Forbidden(localizer)
            : Result.Success();

    /// <summary>
    /// Refuses bulk-all delete or deactivation batches when any targeted group is an active-restriction
    /// group containing the non-protected caller as a member.
    /// </summary>
    internal static async Task<Result> EnsureNoSelfRestrictingTargetAsync(
        IUserGroupRepository repository,
        ICurrentUser currentUser,
        IReadOnlyCollection<Guid> targetGroupIds,
        ILocalizer localizer,
        CancellationToken ct
    )
    {
        if (
            targetGroupIds.Count == 0
            || AccountScopePolicyHelper.IsSystemProtectedAdmin(currentUser)
            || currentUser.Id is not Guid callerId
            || callerId == Guid.Empty
        )
        {
            return Result.Success();
        }

        var callerGroups = await repository.GetGroupsForAdminAsync(callerId, ct);
        if (callerGroups is not { Count: > 0 })
            return Result.Success();

        var targetSet = targetGroupIds as IReadOnlySet<Guid> ?? targetGroupIds.ToHashSet();
        return callerGroups.Any(group =>
            targetSet.Contains(group.Id) && HasActiveRestrictions(group)
        )
            ? AccountScopePolicyHelper.Forbidden(localizer)
            : Result.Success();
    }
}
