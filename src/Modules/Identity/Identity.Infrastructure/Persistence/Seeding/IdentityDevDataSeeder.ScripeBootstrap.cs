using Core.Domain.ReferenceData;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Bootstrap super-role, unlocked bootstrap admin, and non-platform tenant permission syncing
/// for the sovereign <c>SCRIPE</c> internal tenant under development seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task<Guid> EnsureScripeSuperAdminRoleAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var role = await context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                r =>
                    r.TenantId == scripeTenantId
                    && r.Code == InternalTenantConstants.ScripeTenantSuperAdminRoleCode,
                ct
            );

        if (role is null)
        {
            role = new Role
            {
                Id = Guid.NewGuid(),
                NameEn = "Super Admin - SCRIPE",
                NameAr = "المدير الأعلى - SCRIPE",
                Code = InternalTenantConstants.ScripeTenantSuperAdminRoleCode,
                DescriptionEn = "Full operational control within SCRIPE internal workspace",
                DescriptionAr = "صلاحيات الإدارة الكاملة لمساحة عمل سكرايب الداخلية",
                TenantId = scripeTenantId,
                IsTenantSuperAdmin = true,
                IsSystem = true,
                IsDeletable = false,
                IsPermissionLocked = true,
                IsActive = true,
                IsDeleted = false,
                Priority = 0,
                DefaultLandingTarget = "overview",
                IsLandingEnforced = false,
                CreatedAt = utcNow.AddMonths(-12),
            };
            await context.Roles.AddAsync(role, ct);
            await context.SaveChangesAsync(ct);
            return role.Id;
        }

        var changed = false;
        if (role.NameEn != "Super Admin - SCRIPE")
        {
            role.NameEn = "Super Admin - SCRIPE";
            changed = true;
        }
        if (role.NameAr != "المدير الأعلى - SCRIPE")
        {
            role.NameAr = "المدير الأعلى - SCRIPE";
            changed = true;
        }
        if (!role.IsTenantSuperAdmin)
        {
            role.IsTenantSuperAdmin = true;
            changed = true;
        }
        if (!role.IsSystem)
        {
            role.IsSystem = true;
            changed = true;
        }
        if (role.IsDeletable)
        {
            role.IsDeletable = false;
            changed = true;
        }
        if (!role.IsPermissionLocked)
        {
            role.IsPermissionLocked = true;
            changed = true;
        }
        if (!role.IsActive)
        {
            role.IsActive = true;
            changed = true;
        }
        if (role.IsDeleted)
        {
            role.IsDeleted = false;
            role.DeletedAt = null;
            changed = true;
        }
        if (role.Priority != 0)
        {
            role.Priority = 0;
            changed = true;
        }
        if (role.DefaultLandingTarget != "overview")
        {
            role.DefaultLandingTarget = "overview";
            changed = true;
        }
        if (role.IsLandingEnforced)
        {
            role.IsLandingEnforced = false;
            changed = true;
        }
        if (changed)
        {
            role.AdvanceRowVersion();
            await context.SaveChangesAsync(ct);
        }

        return role.Id;
    }

    private static async Task<Guid> EnsureScripeBootstrapAdminUnlockedAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        Guid superRoleId,
        string hashedPassword,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var admin = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == scripeTenantId
                    && (
                        a.Username == InternalTenantConstants.ScripeTenantAdminUsername
                        || a.Email == InternalTenantConstants.DefaultScripeTenantAdminEmail
                        || (a.IsProtected && a.IsSuperAdmin)
                    ),
                ct
            );

        if (admin is null)
        {
            admin = new global::Identity.Domain.Entities.User
            {
                Id = Guid.NewGuid(),
                Username = InternalTenantConstants.ScripeTenantAdminUsername,
                Email = InternalTenantConstants.DefaultScripeTenantAdminEmail,
                FirstName = "SCRIPE",
                LastName = "Admin",
                PhoneNumber = "+201000000100",
                PasswordHash = hashedPassword,
                MustChangePassword = false,
                TenantId = scripeTenantId,
                IsSuperAdmin = false,
                IsProtected = true,
                IsLastSuperAdminInTenant = true,
                IsActive = true,
                IsDeleted = false,
                IsAccountActivated = true,
                StaffCode = "#SCR-HQ-001",
                ClubAffiliation = "SCRIPE Internal HQ",
                ActiveBranchName = "Cairo HQ & Showcase Hub",
                CreatedAt = utcNow.AddMonths(-12),
            };
            await context.Users.AddAsync(admin, ct);
        }
        else
        {
            admin.PasswordHash = hashedPassword;
            admin.MustChangePassword = false;
            admin.IsActive = true;
            admin.IsDeleted = false;
            admin.DeletedAt = null;
            admin.IsAccountActivated = true;
            admin.IsProtected = true;
            admin.IsLastSuperAdminInTenant = true;
            admin.FailedLoginAttempts = 0;
            admin.LockoutEnd = null;
        }

        await context.SaveChangesAsync(ct);

        var hasRole = await context
            .AdminRoles.IgnoreQueryFilters()
            .AnyAsync(
                ar =>
                    ar.AdminId == admin.Id
                    && ar.RoleId == superRoleId
                    && ar.TenantId == scripeTenantId
                    && !ar.IsDeleted,
                ct
            );

        if (!hasRole)
        {
            await context.AdminRoles.AddAsync(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = admin.Id,
                    RoleId = superRoleId,
                    TenantId = scripeTenantId,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = utcNow.AddMonths(-12),
                },
                ct
            );
            await context.SaveChangesAsync(ct);
        }

        return admin.Id;
    }

    private static async Task UnlockScripeBootstrapAdminInDevAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var scripeTenantId = await context
            .Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => !t.IsDeleted && t.Code == InternalTenantConstants.ScripeTenantCode)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(ct);

        if (!scripeTenantId.HasValue)
            return;

        var existingScripeAdmin = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == scripeTenantId.Value
                    && (
                        a.Username == InternalTenantConstants.ScripeTenantAdminUsername
                        || a.Email == InternalTenantConstants.DefaultScripeTenantAdminEmail
                        || (a.IsProtected && a.IsSuperAdmin)
                    ),
                ct
            );

        if (existingScripeAdmin is null)
            return;

        existingScripeAdmin.PasswordHash = hashedPassword;
        existingScripeAdmin.MustChangePassword = false;
        existingScripeAdmin.IsActive = true;
        existingScripeAdmin.IsDeleted = false;
        existingScripeAdmin.DeletedAt = null;
        existingScripeAdmin.IsAccountActivated = true;
        existingScripeAdmin.IsProtected = true;
        existingScripeAdmin.IsLastSuperAdminInTenant = true;
        existingScripeAdmin.FailedLoginAttempts = 0;
        existingScripeAdmin.LockoutEnd = null;
        await context.SaveChangesAsync(ct);

        logger.LogInformation(
            "Unlocked SCRIPE internal admin '{Username}' for local development UAT login",
            existingScripeAdmin.Username
        );
    }
}
