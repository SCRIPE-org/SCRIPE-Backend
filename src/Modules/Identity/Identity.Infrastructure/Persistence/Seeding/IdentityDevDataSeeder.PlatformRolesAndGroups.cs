using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Platform role and user group assignment helpers for seeded development operators.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task AssignPlatformRolesAndGroupsAsync(
        IdentityDbContext context,
        Guid superUserId,
        Guid opsUserId,
        Guid auditorUserId,
        Guid supportUserId,
        CancellationToken ct
    )
    {
        // Platform Roles
        var superUserRole = await context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Code == "SYSTEM_SUPER_USER", ct);
        if (superUserRole != null)
        {
            if (
                !await context
                    .UserRoles.IgnoreQueryFilters()
                    .AnyAsync(ar => ar.UserId == superUserId && ar.RoleId == superUserRole.Id, ct)
            )
            {
                await context.UserRoles.AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = superUserId,
                        RoleId = superUserRole.Id,
                        TenantId = null,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    },
                    ct
                );
            }

            if (
                !await context
                    .UserRoles.IgnoreQueryFilters()
                    .AnyAsync(ar => ar.UserId == opsUserId && ar.RoleId == superUserRole.Id, ct)
            )
            {
                await context.UserRoles.AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = opsUserId,
                        RoleId = superUserRole.Id,
                        TenantId = null,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-6),
                    },
                    ct
                );
            }
        }

        var defaultRole = await context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Code == "SYSTEM_DEFAULT", ct);
        if (defaultRole != null)
        {
            if (
                !await context
                    .UserRoles.IgnoreQueryFilters()
                    .AnyAsync(ar => ar.UserId == auditorUserId && ar.RoleId == defaultRole.Id, ct)
            )
            {
                await context.UserRoles.AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = auditorUserId,
                        RoleId = defaultRole.Id,
                        TenantId = null,
                        InheritToChildren = false,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-3),
                    },
                    ct
                );
            }
        }

        // Platform Support Role (Read-only cross-tenant customer assistance and telemetry)
        var supportRole = await context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Code == "PLATFORM_SUPPORT", ct);
        if (supportRole == null)
        {
            supportRole = new Role
            {
                Id = DevSeedConstants.PlatformSupportRoleId,
                NameEn = "Platform Support Specialist",
                NameAr = "أخصائي الدعم الفني للمنصة",
                Code = "PLATFORM_SUPPORT",
                DescriptionEn =
                    "Cross-tenant customer service and diagnostics with read-only access",
                DescriptionAr = "خدمة العملاء والدعم الفني للمستأجرين بصلاحيات قراءة فقط",
                TenantId = null,
                IsSystem = true,
                IsDeletable = false,
                IsActive = true,
                Priority = 200,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            };
            await context.Roles.AddAsync(supportRole, ct);
            await context.SaveChangesAsync(ct);

            var allPerms = await context.Permissions.AsNoTracking().ToListAsync(ct);
            var supportPermCandidates = allPerms
                .Where(p => p.Action == "view" || p.Action == "view_details")
                .Where(p =>
                    p.Resource == "users"
                    || p.Resource == "tenants"
                    || p.Resource == "contacts"
                    || p.Resource == "facilities"
                    || p.Resource == "reservations"
                    || p.Resource == "subscriptions"
                    || p.Resource == "invoices"
                    || p.Resource == "audit-logs"
                    || p.Resource == "compliance_dashboard"
                )
                .GroupBy(p => p.Id)
                .Select(g => g.First())
                .ToList();

            var supportRolePerms = supportPermCandidates
                .Select(p => new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = supportRole.Id,
                    PermissionId = p.Id,
                    ScopeOverride = "global",
                    RestrictedFieldsJson = "[]",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-6),
                })
                .ToList();

            if (supportRolePerms.Count > 0)
            {
                await context.RolePermissions.AddRangeAsync(supportRolePerms, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        if (
            !await context
                .UserRoles.IgnoreQueryFilters()
                .AnyAsync(ar => ar.UserId == supportUserId && ar.RoleId == supportRole.Id, ct)
        )
        {
            await context.UserRoles.AddAsync(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    UserId = supportUserId,
                    RoleId = supportRole.Id,
                    TenantId = null,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-3),
                },
                ct
            );
            await context.SaveChangesAsync(ct);
        }

        // Platform User Groups
        var opsGroup = await context
            .UserGroups.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.Code == "GLOBAL_OPS" && g.TenantId == null, ct);
        if (opsGroup == null)
        {
            opsGroup = new UserGroup
            {
                Id = Guid.NewGuid(),
                NameEn = "Global Operations Squad",
                NameAr = "فريق العمليات العامة",
                Code = "GLOBAL_OPS",
                DescriptionEn = "Core infrastructure and operations engineers",
                DescriptionAr = "مهندسو البنية التحتية والعمليات المركزية",
                TenantId = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            };
            await context.UserGroups.AddAsync(opsGroup, ct);
            await context.SaveChangesAsync(ct);
        }

        if (
            !await context
                .UserGroupMemberships.IgnoreQueryFilters()
                .AnyAsync(aug => aug.UserId == opsUserId && aug.UserGroupId == opsGroup.Id, ct)
        )
        {
            await context.UserGroupMemberships.AddAsync(
                new UserGroupMembership
                {
                    Id = Guid.NewGuid(),
                    UserId = opsUserId,
                    UserGroupId = opsGroup.Id,
                },
                ct
            );
        }

        await context.SaveChangesAsync(ct);
    }
}
