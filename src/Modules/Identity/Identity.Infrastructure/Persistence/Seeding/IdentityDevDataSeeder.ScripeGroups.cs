using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Authoritative 10-UserGroup seeding, primary <see cref="UserGroupRole"/> linking, and
/// <c>GRP_SCRIPE_PII_MASKED</c> dotted-resource <see cref="UserGroupRestriction"/> overlays
/// for the <c>SCRIPE</c> internal tenant.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task<Dictionary<string, UserGroup>> SeedScripeInternalUserGroupsAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        IReadOnlyDictionary<string, Role> rolesByCode,
        DateTime utcNow,
        ILogger logger,
        CancellationToken ct
    )
    {
        var groupCodes = ScripeUserGroupSpecs
            .Select(s => s.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingGroups = await context
            .UserGroups.IgnoreQueryFilters()
            .Where(g => g.TenantId == scripeTenantId && groupCodes.Contains(g.Code))
            .ToListAsync(ct);

        var groupsByCode = existingGroups.ToDictionary(
            g => g.Code,
            StringComparer.OrdinalIgnoreCase
        );
        var groupChanges = 0;

        foreach (var spec in ScripeUserGroupSpecs)
        {
            if (!groupsByCode.TryGetValue(spec.Code, out var group))
            {
                group = new UserGroup
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(
                        scripeTenantId,
                        $"ScripeUserGroup:{spec.Code}",
                        1
                    ),
                    TenantId = scripeTenantId,
                    Code = spec.Code,
                    NameEn = spec.NameEn,
                    NameAr = spec.NameAr,
                    DescriptionEn = spec.DescriptionEn,
                    DescriptionAr = spec.DescriptionAr,
                    IsActive = true,
                    IsDeleted = false,
                    CreatedAt = utcNow.AddMonths(-6),
                };
                await context.UserGroups.AddAsync(group, ct);
                groupsByCode[spec.Code] = group;
                groupChanges++;
            }
            else if (ApplyScripeGroupMetadata(group, spec))
            {
                groupChanges++;
            }
        }

        if (groupChanges > 0)
        {
            await context.SaveChangesAsync(ct);
        }

        var roleLinksChanged = await SyncScripeUserGroupRolesAsync(
            context,
            groupsByCode,
            rolesByCode,
            utcNow,
            ct
        );

        var restrictionsChanged = await SyncScripePiiMaskedRestrictionsAsync(
            context,
            groupsByCode["GRP_SCRIPE_PII_MASKED"].Id,
            utcNow,
            ct
        );

        if (groupChanges + roleLinksChanged + restrictionsChanged > 0)
        {
            logger.LogInformation(
                "Synchronized SCRIPE UserGroups ({Groups} groups, {Roles} role links, {Restrictions} PII restriction overlays)",
                groupsByCode.Count,
                roleLinksChanged,
                restrictionsChanged
            );
        }

        return groupsByCode;
    }

    private static bool ApplyScripeGroupMetadata(UserGroup group, ScripeUserGroupSpec spec)
    {
        var changed = false;
        if (group.NameEn != spec.NameEn)
        {
            group.NameEn = spec.NameEn;
            changed = true;
        }
        if (group.NameAr != spec.NameAr)
        {
            group.NameAr = spec.NameAr;
            changed = true;
        }
        if (group.DescriptionEn != spec.DescriptionEn)
        {
            group.DescriptionEn = spec.DescriptionEn;
            changed = true;
        }
        if (group.DescriptionAr != spec.DescriptionAr)
        {
            group.DescriptionAr = spec.DescriptionAr;
            changed = true;
        }
        if (!group.IsActive)
        {
            group.IsActive = true;
            changed = true;
        }
        if (group.IsDeleted)
        {
            group.IsDeleted = false;
            group.DeletedAt = null;
            changed = true;
        }
        if (changed)
        {
            group.AdvanceRowVersion();
        }
        return changed;
    }

    private static async Task<int> SyncScripeUserGroupRolesAsync(
        IdentityDbContext context,
        IReadOnlyDictionary<string, UserGroup> groupsByCode,
        IReadOnlyDictionary<string, Role> rolesByCode,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var groupIds = groupsByCode.Values.Select(g => g.Id).ToList();
        var existingLinks = await context
            .UserGroupRoles.IgnoreQueryFilters()
            .Where(ugr => groupIds.Contains(ugr.UserGroupId))
            .ToListAsync(ct);

        var changes = 0;
        foreach (var spec in ScripeUserGroupSpecs)
        {
            var groupId = groupsByCode[spec.Code].Id;
            Guid? desiredRoleId =
                spec.PrimaryRoleCode is not null
                && rolesByCode.TryGetValue(spec.PrimaryRoleCode, out var r)
                    ? r.Id
                    : null;

            var groupLinks = existingLinks.Where(l => l.UserGroupId == groupId).ToList();
            foreach (var stale in groupLinks.Where(l => l.RoleId != desiredRoleId))
            {
                context.UserGroupRoles.Remove(stale);
                changes++;
            }

            if (desiredRoleId.HasValue)
            {
                var match = groupLinks.FirstOrDefault(l => l.RoleId == desiredRoleId.Value);
                if (match is null)
                {
                    await context.UserGroupRoles.AddAsync(
                        new UserGroupRole
                        {
                            Id = Guid.NewGuid(),
                            UserGroupId = groupId,
                            RoleId = desiredRoleId.Value,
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

    private static async Task<int> SyncScripePiiMaskedRestrictionsAsync(
        IdentityDbContext context,
        Guid piiGroupId,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var existing = await context
            .UserGroupRestrictions.IgnoreQueryFilters()
            .Where(r => r.UserGroupId == piiGroupId)
            .ToListAsync(ct);

        var byCode = existing
            .GroupBy(r => r.PermissionCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var changes = 0;
        foreach (var row in existing)
        {
            if (!ScripePiiMaskedRestrictions.ContainsKey(row.PermissionCode))
            {
                context.UserGroupRestrictions.Remove(row);
                changes++;
            }
        }

        foreach (var (permCode, json) in ScripePiiMaskedRestrictions)
        {
            if (!byCode.TryGetValue(permCode, out var matches) || matches.Count == 0)
            {
                await context.UserGroupRestrictions.AddAsync(
                    new UserGroupRestriction
                    {
                        Id = DevSeedConstants.CreateDeterministicGuid(
                            piiGroupId,
                            $"UserGroupRestriction:{permCode}",
                            1
                        ),
                        UserGroupId = piiGroupId,
                        PermissionCode = permCode,
                        RestrictedFieldsJson = json,
                        IsDeleted = false,
                        CreatedAt = utcNow.AddMonths(-6),
                    },
                    ct
                );
                changes++;
                continue;
            }

            var primary = matches[0];
            if (
                primary.IsDeleted
                || !string.Equals(primary.RestrictedFieldsJson, json, StringComparison.Ordinal)
            )
            {
                primary.RestrictedFieldsJson = json;
                primary.IsDeleted = false;
                primary.DeletedAt = null;
                changes++;
            }

            foreach (var dup in matches.Skip(1))
            {
                context.UserGroupRestrictions.Remove(dup);
                changes++;
            }
        }

        if (changes > 0)
        {
            await context.SaveChangesAsync(ct);
        }

        return changes;
    }
}
