using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// User-group membership synchronization for the SCRIPE internal tenant staff under <see cref="IdentityDevDataSeeder"/>.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task<int> SyncScripeStaffGroupMembershipsAsync(
        IdentityDbContext context,
        IReadOnlyList<ScripeInternalStaffAccountSpec> specs,
        IReadOnlyDictionary<Guid, global::Identity.Domain.Entities.User> adminsBySpec,
        IReadOnlyDictionary<string, UserGroup> groupsByCode,
        IReadOnlyList<Guid> trackedAdminIds,
        HashSet<Guid> managedGroupIds,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var existingMemberships = await context
            .UserGroupMemberships.IgnoreQueryFilters()
            .Where(aug => trackedAdminIds.Contains(aug.UserId))
            .ToListAsync(ct);

        var changes = 0;
        foreach (var spec in specs)
        {
            var adminId = adminsBySpec[spec.AdminId].Id;
            var desiredGroupIds = spec
                .GroupCodes.Where(groupsByCode.ContainsKey)
                .Select(c => groupsByCode[c].Id)
                .ToHashSet();

            var adminLinks = existingMemberships.Where(m => m.UserId == adminId).ToList();
            foreach (
                var stale in adminLinks.Where(m =>
                    managedGroupIds.Contains(m.UserGroupId)
                    && !desiredGroupIds.Contains(m.UserGroupId)
                )
            )
            {
                context.UserGroupMemberships.Remove(stale);
                changes++;
            }

            foreach (var groupId in desiredGroupIds)
            {
                var match = adminLinks.FirstOrDefault(m => m.UserGroupId == groupId);
                if (match is null)
                {
                    await context.UserGroupMemberships.AddAsync(
                        new UserGroupMembership
                        {
                            Id = Guid.NewGuid(),
                            UserId = adminId,
                            UserGroupId = groupId,
                            IsDeleted = false,
                            CreatedAt = utcNow.AddMonths(-6),
                        },
                        ct
                    );
                    changes++;
                }
                else if (match.IsDeleted)
                {
                    match.IsDeleted = false;
                    match.DeletedAt = null;
                    changes++;
                }
            }
        }

        if (changes > 0)
        {
            await context.SaveChangesAsync(ct);
        }

        return changes;
    }
}
