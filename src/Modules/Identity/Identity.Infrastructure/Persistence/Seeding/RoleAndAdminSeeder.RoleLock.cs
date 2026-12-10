using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

public static partial class RoleAndAdminSeeder
{
    private static async Task SetRolePermissionLockAsync(
        IdentityDbContext context,
        Guid roleId,
        bool isLocked,
        bool isInMemory,
        CancellationToken ct
    )
    {
        if (isInMemory)
        {
            var trackedRole = await context
                .Roles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.Id == roleId, ct);
            if (trackedRole != null)
            {
                trackedRole.IsPermissionLocked = isLocked;
                await context.SaveChangesAsync(ct);
            }

            return;
        }

        await context
            .Roles.IgnoreQueryFilters()
            .Where(r => r.Id == roleId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsPermissionLocked, isLocked), ct);
    }
}
