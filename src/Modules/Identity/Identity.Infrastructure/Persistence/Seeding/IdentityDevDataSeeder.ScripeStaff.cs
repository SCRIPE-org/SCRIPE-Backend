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
        var specIds = specs.Select(s => s.AdminId).ToHashSet();
        var specUsernames = specs
            .Select(s => s.Username)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var specEmails = specs.Select(s => s.Email).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingAdmins = await context
            .Admins.IgnoreQueryFilters()
            .Where(a =>
                a.TenantId == scripeTenantId
                && (
                    specIds.Contains(a.Id)
                    || specUsernames.Contains(a.Username)
                    || specEmails.Contains(a.Email)
                )
            )
            .ToListAsync(ct);

        var adminIds = new List<Guid>(specs.Count);
        var adminsBySpec = new Dictionary<Guid, Admin>();
        var adminChanges = 0;

        foreach (var spec in specs)
        {
            var admin = existingAdmins.FirstOrDefault(a =>
                a.Id == spec.AdminId
                || string.Equals(a.Username, spec.Username, StringComparison.OrdinalIgnoreCase)
                || string.Equals(a.Email, spec.Email, StringComparison.OrdinalIgnoreCase)
            );

            if (admin is null)
            {
                admin = new Admin
                {
                    Id = spec.AdminId,
                    Username = spec.Username,
                    Email = spec.Email,
                    FirstName = spec.FirstName,
                    LastName = spec.LastName,
                    PhoneNumber = spec.PhoneNumber,
                    PasswordHash = hashedPassword,
                    MustChangePassword = false,
                    TenantId = scripeTenantId,
                    IsSuperAdmin = false,
                    IsProtected = false,
                    IsActive = true,
                    IsDeleted = false,
                    IsAccountActivated = true,
                    StaffCode = spec.StaffCode,
                    ClubAffiliation = "SCRIPE Internal HQ",
                    ActiveBranchName = "Cairo HQ & Showcase Hub",
                    CreatedAt = utcNow.AddMonths(-6),
                };
                await context.Admins.AddAsync(admin, ct);
                adminChanges++;
            }
            else if (ApplyScripeStaffDefaults(admin, spec, hashedPassword))
            {
                adminChanges++;
            }

            adminsBySpec[spec.AdminId] = admin;
            adminIds.Add(admin.Id);
        }

        if (adminChanges > 0)
        {
            await context.SaveChangesAsync(ct);
        }

        var trackedAdminIds = adminsBySpec.Values.Select(a => a.Id).Distinct().ToList();
        var managedRoleIds = rolesByCode.Values.Select(r => r.Id).ToHashSet();
        var managedGroupIds = groupsByCode.Values.Select(g => g.Id).ToHashSet();

        var roleChanges = await SyncScripeStaffAdminRolesAsync(
            context,
            scripeTenantId,
            specs,
            adminsBySpec,
            rolesByCode,
            trackedAdminIds,
            managedRoleIds,
            utcNow,
            ct
        );

        var groupChanges = await SyncScripeStaffGroupMembershipsAsync(
            context,
            specs,
            adminsBySpec,
            groupsByCode,
            trackedAdminIds,
            managedGroupIds,
            utcNow,
            ct
        );

        if (adminChanges + roleChanges + groupChanges > 0)
        {
            logger.LogInformation(
                "Synchronized {Count} SCRIPE internal staff accounts ({AdminChanges} profile updates, {RoleChanges} role links, {GroupChanges} group memberships)",
                specs.Count,
                adminChanges,
                roleChanges,
                groupChanges
            );
        }

        return adminIds;
    }

    private static bool ApplyScripeStaffDefaults(
        Admin admin,
        ScripeInternalStaffAccountSpec spec,
        string hashedPassword
    )
    {
        var changed = false;
        if (!string.Equals(admin.FirstName, spec.FirstName, StringComparison.Ordinal))
        {
            admin.FirstName = spec.FirstName;
            changed = true;
        }
        if (!string.Equals(admin.LastName, spec.LastName, StringComparison.Ordinal))
        {
            admin.LastName = spec.LastName;
            changed = true;
        }
        if (!string.Equals(admin.PhoneNumber, spec.PhoneNumber, StringComparison.Ordinal))
        {
            admin.PhoneNumber = spec.PhoneNumber;
            changed = true;
        }
        if (!string.Equals(admin.StaffCode, spec.StaffCode, StringComparison.Ordinal))
        {
            admin.StaffCode = spec.StaffCode;
            changed = true;
        }
        if (!string.Equals(admin.PasswordHash, hashedPassword, StringComparison.Ordinal))
        {
            admin.PasswordHash = hashedPassword;
            changed = true;
        }
        if (admin.MustChangePassword)
        {
            admin.MustChangePassword = false;
            changed = true;
        }
        if (!admin.IsActive)
        {
            admin.IsActive = true;
            changed = true;
        }
        if (admin.IsDeleted)
        {
            admin.IsDeleted = false;
            admin.DeletedAt = null;
            changed = true;
        }
        if (!admin.IsAccountActivated)
        {
            admin.IsAccountActivated = true;
            changed = true;
        }
        if (admin.IsProtected)
        {
            admin.IsProtected = false;
            changed = true;
        }
        if (admin.FailedLoginAttempts != 0)
        {
            admin.FailedLoginAttempts = 0;
            changed = true;
        }
        if (admin.LockoutEnd is not null)
        {
            admin.LockoutEnd = null;
            changed = true;
        }
        return changed;
    }

    private static async Task<int> SyncScripeStaffAdminRolesAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        IReadOnlyList<ScripeInternalStaffAccountSpec> specs,
        IReadOnlyDictionary<Guid, Admin> adminsBySpec,
        IReadOnlyDictionary<string, Role> rolesByCode,
        IReadOnlyList<Guid> trackedAdminIds,
        HashSet<Guid> managedRoleIds,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var existingLinks = await context
            .AdminRoles.IgnoreQueryFilters()
            .Where(ar => trackedAdminIds.Contains(ar.AdminId) && ar.TenantId == scripeTenantId)
            .ToListAsync(ct);

        var changes = 0;
        foreach (var spec in specs)
        {
            var adminId = adminsBySpec[spec.AdminId].Id;
            var desiredRoleIds = spec
                .RoleCodes.Where(rolesByCode.ContainsKey)
                .Select(c => rolesByCode[c].Id)
                .ToHashSet();

            var adminLinks = existingLinks.Where(l => l.AdminId == adminId).ToList();
            foreach (
                var stale in adminLinks.Where(l =>
                    managedRoleIds.Contains(l.RoleId) && !desiredRoleIds.Contains(l.RoleId)
                )
            )
            {
                context.AdminRoles.Remove(stale);
                changes++;
            }

            foreach (var roleId in desiredRoleIds)
            {
                var match = adminLinks.FirstOrDefault(l => l.RoleId == roleId);
                if (match is null)
                {
                    await context.AdminRoles.AddAsync(
                        new AdminRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = adminId,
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

    private static async Task<int> SyncScripeStaffGroupMembershipsAsync(
        IdentityDbContext context,
        IReadOnlyList<ScripeInternalStaffAccountSpec> specs,
        IReadOnlyDictionary<Guid, Admin> adminsBySpec,
        IReadOnlyDictionary<string, UserGroup> groupsByCode,
        IReadOnlyList<Guid> trackedAdminIds,
        HashSet<Guid> managedGroupIds,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var existingMemberships = await context
            .AdminUserGroups.IgnoreQueryFilters()
            .Where(aug => trackedAdminIds.Contains(aug.AdminId))
            .ToListAsync(ct);

        var changes = 0;
        foreach (var spec in specs)
        {
            var adminId = adminsBySpec[spec.AdminId].Id;
            var desiredGroupIds = spec
                .GroupCodes.Where(groupsByCode.ContainsKey)
                .Select(c => groupsByCode[c].Id)
                .ToHashSet();

            var adminLinks = existingMemberships.Where(m => m.AdminId == adminId).ToList();
            foreach (
                var stale in adminLinks.Where(m =>
                    managedGroupIds.Contains(m.UserGroupId)
                    && !desiredGroupIds.Contains(m.UserGroupId)
                )
            )
            {
                context.AdminUserGroups.Remove(stale);
                changes++;
            }

            foreach (var groupId in desiredGroupIds)
            {
                var match = adminLinks.FirstOrDefault(m => m.UserGroupId == groupId);
                if (match is null)
                {
                    await context.AdminUserGroups.AddAsync(
                        new AdminUserGroup
                        {
                            Id = Guid.NewGuid(),
                            AdminId = adminId,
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
