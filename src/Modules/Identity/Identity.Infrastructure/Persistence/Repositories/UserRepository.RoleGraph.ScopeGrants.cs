using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Active scoped grant and operational grant queries for role-graph hydration.
/// </summary>
public partial class UserRepository
{
    private async Task PopulateActiveScopeGrantsAsync(
        global::Identity.Domain.Entities.User admin,
        Guid adminId,
        DateTime nowUtc,
        bool hasScopeGrants,
        bool hasOperationalScopeGrants,
        CancellationToken ct
    )
    {
        var context = (IdentityDbContext)Context;
        if (hasScopeGrants)
        {
            admin.ActiveScopeGrants = await context
                .ScopeGrants.IgnoreQueryFilters()
                .AsNoTracking()
                .Include(sg => sg.Permission)
                .Where(sg =>
                    sg.AdminId == adminId
                    && !sg.IsDeleted
                    && !sg.IsRevoked
                    && (!sg.ExpiresAt.HasValue || sg.ExpiresAt > nowUtc)
                    && sg.Permission != null
                    && !sg.Permission.IsDeleted
                    && sg.Permission.IsActive
                )
                .ToListAsync(ct);
        }

        if (hasOperationalScopeGrants)
        {
            admin.ActiveOperationalScopeGrants = await context
                .OperationalScopeGrants.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(og =>
                    og.AdminId == adminId
                    && !og.IsDeleted
                    && !og.IsRevoked
                    && (!og.ExpiresAt.HasValue || og.ExpiresAt > nowUtc)
                )
                .ToListAsync(ct);
        }
    }
}
