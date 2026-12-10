using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public partial class AdminRepository
{
    private async Task PopulateActiveScopeGrantsAsync(
        Admin admin,
        Guid adminId,
        DateTime nowUtc,
        CancellationToken ct
    )
    {
        var context = (IdentityDbContext)Context;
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
