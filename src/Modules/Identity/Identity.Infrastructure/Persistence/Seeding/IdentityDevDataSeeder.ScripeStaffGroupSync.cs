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
        IReadOnlyDictionary<Guid, global::Identity.Domain.Entities.User> usersBySpec,
        IReadOnlyDictionary<string, UserGroup> groupsByCode,
        IReadOnlyList<Guid> trackedUserIds,
        HashSet<Guid> managedGroupIds,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var existingMemberships = await context
            .UserGroupMemberships.IgnoreQueryFilters()
            .Where(aug => trackedUserIds.Contains(aug.UserId))
            .ToListAsync(ct);

        var changes = 0;
        foreach (var spec in specs)
        {
            var userId = usersBySpec[spec.UserId].Id;
            var desiredGroupIds = spec
                .GroupCodes.Where(groupsByCode.ContainsKey)
                .Select(c => groupsByCode[c].Id)
                .ToHashSet();

            var userLinks = existingMemberships.Where(m => m.UserId == userId).ToList();
            foreach (
                var stale in userLinks.Where(m =>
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
                var match = userLinks.FirstOrDefault(m => m.UserGroupId == groupId);
                if (match is null)
                {
                    await context.UserGroupMemberships.AddAsync(
                        new UserGroupMembership
                        {
                            Id = Guid.NewGuid(),
                            UserId = userId,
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
