using Core.Application.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Application.Services;

public static partial class HrmsBranchScopeHelper
{
    /// <summary>
    /// Bumps the operational scope cache stamp for an identity-linked staff member so cached
    /// authorization/branch views reflect updated branch or organizational unit placements.
    /// </summary>
    public static async Task BumpStaffScopeStampAsync(
        IOperationalScopeCacheStampService? cacheStamp,
        StaffMember? staff,
        CancellationToken ct
    )
    {
        await BumpUserScopeStampAsync(cacheStamp, staff?.IdentityUserId, staff?.TenantId, ct);
    }

    /// <summary>
    /// Bumps the operational scope cache stamp for an explicit user/tenant tuple when valid.
    /// </summary>
    public static async Task BumpUserScopeStampAsync(
        IOperationalScopeCacheStampService? cacheStamp,
        Guid? identityUserId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (
            cacheStamp is not null
            && identityUserId is { } uid
            && uid != Guid.Empty
            && tenantId is { } tid
            && tid != Guid.Empty
        )
        {
            await cacheStamp.BumpAsync(uid, tid, ct);
        }
    }
}
