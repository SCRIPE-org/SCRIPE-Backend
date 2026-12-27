using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Idempotent development staff provisioning, multi-role binding, and group enrollment
/// for the sovereign <c>SCRIPE</c> internal tenant under <see cref="IdentityDevDataSeeder"/>.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task<List<Guid>> SeedScripeInternalStaffAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        IReadOnlyDictionary<string, Role> rolesByCode,
        IReadOnlyDictionary<string, UserGroup> groupsByCode,
        string hashedPassword,
        DateTime utcNow,
        ILogger logger,
        CancellationToken ct
    )
    {
        var specs = GetScripeInternalStaffSpecs(scripeTenantId);
        var specIds = specs.Select(s => s.UserId).ToHashSet();
        var specUsernames = specs
            .Select(s => s.Username)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var specEmails = specs.Select(s => s.Email).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingUsers = await context
            .Users.IgnoreQueryFilters()
            .Where(a =>
                a.TenantId == scripeTenantId
                && (
                    specIds.Contains(a.Id)
                    || specUsernames.Contains(a.Username)
                    || specEmails.Contains(a.Email)
                )
            )
            .ToListAsync(ct);

        var userIds = new List<Guid>(specs.Count);
        var usersBySpec = new Dictionary<Guid, global::Identity.Domain.Entities.User>();
        var userChanges = 0;

        foreach (var spec in specs)
        {
            var user = existingUsers.FirstOrDefault(a =>
                a.Id == spec.UserId
                || string.Equals(a.Username, spec.Username, StringComparison.OrdinalIgnoreCase)
                || string.Equals(a.Email, spec.Email, StringComparison.OrdinalIgnoreCase)
            );

            if (user is null)
            {
                user = new global::Identity.Domain.Entities.User
                {
                    Id = spec.UserId,
                    Username = spec.Username,
                    Email = spec.Email,
                    FirstName = spec.FirstName,
                    LastName = spec.LastName,
                    PhoneNumber = spec.PhoneNumber,
                    PasswordHash = hashedPassword,
                    MustChangePassword = false,
                    TenantId = scripeTenantId,
                    IsSuperUser = false,
                    IsProtected = false,
                    IsActive = true,
                    IsDeleted = false,
                    IsAccountActivated = true,
                    StaffCode = spec.StaffCode,
                    ClubAffiliation = "SCRIPE Internal HQ",
                    ActiveBranchName = "Cairo HQ & Showcase Hub",
                    CreatedAt = utcNow.AddMonths(-6),
                };
                await context.Users.AddAsync(user, ct);
                userChanges++;
            }
            else if (ApplyScripeStaffDefaults(user, spec, hashedPassword))
            {
                userChanges++;
            }

            usersBySpec[spec.UserId] = user;
            userIds.Add(user.Id);
        }

        if (userChanges > 0)
        {
            await context.SaveChangesAsync(ct);
        }

        var trackedUserIds = usersBySpec.Values.Select(a => a.Id).Distinct().ToList();
        var managedRoleIds = rolesByCode.Values.Select(r => r.Id).ToHashSet();
        var managedGroupIds = groupsByCode.Values.Select(g => g.Id).ToHashSet();

        var roleChanges = await SyncScripeStaffUserRolesAsync(
            context,
            scripeTenantId,
            specs,
            usersBySpec,
            rolesByCode,
            trackedUserIds,
            managedRoleIds,
            utcNow,
            ct
        );

        var groupChanges = await SyncScripeStaffGroupMembershipsAsync(
            context,
            specs,
            usersBySpec,
            groupsByCode,
            trackedUserIds,
            managedGroupIds,
            utcNow,
            ct
        );

        if (userChanges + roleChanges + groupChanges > 0)
        {
            logger.LogInformation(
                "Synchronized {Count} SCRIPE internal staff accounts ({UserChanges} profile updates, {RoleChanges} role links, {GroupChanges} group memberships)",
                specs.Count,
                userChanges,
                roleChanges,
                groupChanges
            );
        }

        return userIds;
    }

    private static bool ApplyScripeStaffDefaults(
        global::Identity.Domain.Entities.User user,
        ScripeInternalStaffAccountSpec spec,
        string hashedPassword
    )
    {
        var changed = false;
        if (!string.Equals(user.FirstName, spec.FirstName, StringComparison.Ordinal))
        {
            user.FirstName = spec.FirstName;
            changed = true;
        }
        if (!string.Equals(user.LastName, spec.LastName, StringComparison.Ordinal))
        {
            user.LastName = spec.LastName;
            changed = true;
        }
        if (!string.Equals(user.PhoneNumber, spec.PhoneNumber, StringComparison.Ordinal))
        {
            user.PhoneNumber = spec.PhoneNumber;
            changed = true;
        }
        if (!string.Equals(user.StaffCode, spec.StaffCode, StringComparison.Ordinal))
        {
            user.StaffCode = spec.StaffCode;
            changed = true;
        }
        if (!string.Equals(user.PasswordHash, hashedPassword, StringComparison.Ordinal))
        {
            user.PasswordHash = hashedPassword;
            changed = true;
        }
        if (user.MustChangePassword)
        {
            user.MustChangePassword = false;
            changed = true;
        }
        if (!user.IsActive)
        {
            user.IsActive = true;
            changed = true;
        }
        if (user.IsDeleted)
        {
            user.IsDeleted = false;
            user.DeletedAt = null;
            changed = true;
        }
        if (!user.IsAccountActivated)
        {
            user.IsAccountActivated = true;
            changed = true;
        }
        if (user.IsProtected)
        {
            user.IsProtected = false;
            changed = true;
        }
        if (user.FailedLoginAttempts != 0)
        {
            user.FailedLoginAttempts = 0;
            changed = true;
        }
        if (user.LockoutEnd is not null)
        {
            user.LockoutEnd = null;
            changed = true;
        }
        return changed;
    }

    private static async Task<int> SyncScripeStaffUserRolesAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        IReadOnlyList<ScripeInternalStaffAccountSpec> specs,
        IReadOnlyDictionary<Guid, global::Identity.Domain.Entities.User> usersBySpec,
        IReadOnlyDictionary<string, Role> rolesByCode,
        IReadOnlyList<Guid> trackedUserIds,
        HashSet<Guid> managedRoleIds,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var existingLinks = await context
            .UserRoles.IgnoreQueryFilters()
            .Where(ar => trackedUserIds.Contains(ar.UserId) && ar.TenantId == scripeTenantId)
            .ToListAsync(ct);

        var changes = 0;
        foreach (var spec in specs)
        {
            var userId = usersBySpec[spec.UserId].Id;
            var desiredRoleIds = spec
                .RoleCodes.Where(rolesByCode.ContainsKey)
                .Select(c => rolesByCode[c].Id)
                .ToHashSet();

            var userLinks = existingLinks.Where(l => l.UserId == userId).ToList();
            foreach (
                var stale in userLinks.Where(l =>
                    managedRoleIds.Contains(l.RoleId) && !desiredRoleIds.Contains(l.RoleId)
                )
            )
            {
                context.UserRoles.Remove(stale);
                changes++;
            }

            foreach (var roleId in desiredRoleIds)
            {
                var match = userLinks.FirstOrDefault(l => l.RoleId == roleId);
                if (match is null)
                {
                    await context.UserRoles.AddAsync(
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = userId,
                            RoleId = roleId,
                            TenantId = scripeTenantId,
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
