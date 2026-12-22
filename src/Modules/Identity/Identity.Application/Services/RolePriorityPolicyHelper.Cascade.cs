using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

internal static partial class RolePriorityPolicyHelper
{
    /// <summary>
    /// Validates cascade-admin deletion/deactivation across user-group memberships: blocks protected admins,
    /// fails closed when caller priority is unverifiable, and refuses cascading peers or superiors.
    /// </summary>
    internal static async Task<Result> ValidateCascadeAdminsAsync(
        ICollection<UserGroupMembership> memberships,
        int? callerMinPriority,
        IUserRepository? adminRepository,
        ILocalizer localizer,
        HashSet<Guid>? checkedAdminIds,
        CancellationToken ct
    )
    {
        if (memberships.Count == 0)
            return Result.Success();

        if (memberships.Any(static m => m.Admin is { IsProtected: true }))
            return AccountScopePolicyHelper.Forbidden(localizer);

        if (
            !callerMinPriority.HasValue
            || callerMinPriority.Value == int.MaxValue
            || adminRepository is null
        )
            return AccountScopePolicyHelper.Forbidden(
                localizer,
                ErrorCodes.RoleInsufficientPriority,
                "role.insufficientPriority"
            );

        var now = DateTime.UtcNow;
        foreach (var memberId in memberships.Select(static m => m.AdminId).Distinct())
        {
            if (checkedAdminIds is not null && !checkedAdminIds.Add(memberId))
                continue;

            var memberWithRoles = await adminRepository.GetWithRolesAsync(memberId, ct);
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
