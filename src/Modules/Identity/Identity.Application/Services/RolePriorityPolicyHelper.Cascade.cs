using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

internal static partial class RolePriorityPolicyHelper
{
    /// <summary>
    /// Validates cascade-user deletion/deactivation across user-group memberships: blocks protected users,
    /// fails closed when caller priority is unverifiable, and refuses cascading peers or superiors.
    /// </summary>
    internal static async Task<Result> ValidateCascadeUsersAsync(
        ICollection<UserGroupMembership> memberships,
        int? callerMinPriority,
        IUserRepository? userRepository,
        ILocalizer localizer,
        HashSet<Guid>? checkedUserIds,
        CancellationToken ct
    )
    {
        if (memberships.Count == 0)
            return Result.Success();

        if (memberships.Any(static m => m.User is { IsProtected: true }))
            return AccountScopePolicyHelper.Forbidden(localizer);

        if (
            !callerMinPriority.HasValue
            || callerMinPriority.Value == int.MaxValue
            || userRepository is null
        )
            return AccountScopePolicyHelper.Forbidden(
                localizer,
                ErrorCodes.RoleInsufficientPriority,
                "role.insufficientPriority"
            );

        var now = DateTime.UtcNow;
        foreach (var memberId in memberships.Select(static m => m.UserId).Distinct())
        {
            if (checkedUserIds is not null && !checkedUserIds.Add(memberId))
                continue;

            var memberWithRoles = await userRepository.GetWithRolesAsync(memberId, ct);
            if (memberWithRoles is { IsProtected: true })
                return AccountScopePolicyHelper.Forbidden(localizer);

            var memberBestPriority = memberWithRoles is not null
                ? GetCallerMinActiveRolePriority(memberWithRoles, now)
                : int.MaxValue;
            if (memberBestPriority <= callerMinPriority.Value)
                return AccountScopePolicyHelper.Forbidden(
                    localizer,
                    ErrorCodes.RoleInsufficientPriority,
                    "role.insufficientPriority"
                );
        }

        return Result.Success();
    }
}
