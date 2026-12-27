using Core.Domain.ReferenceData;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Bootstrap super-role, unlocked bootstrap user, and non-platform tenant permission syncing
/// for the sovereign <c>SCRIPE</c> internal tenant under development seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task<Guid> EnsureScripeSuperUserRoleAsync(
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
                    && r.Code == InternalTenantConstants.ScripeTenantSuperUserRoleCode,
                ct
            );

        if (role is null)
        {
            role = new Role
            {
                Id = Guid.NewGuid(),
                NameEn = "Super User - SCRIPE",
                NameAr = "المدير الأعلى - SCRIPE",
                Code = InternalTenantConstants.ScripeTenantSuperUserRoleCode,
                DescriptionEn = "Full operational control within SCRIPE internal workspace",
                DescriptionAr = "صلاحيات الإدارة الكاملة لمساحة عمل سكرايب الداخلية",
                TenantId = scripeTenantId,
                IsTenantSuperUser = true,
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
        if (role.NameEn != "Super User - SCRIPE")
        {
            role.NameEn = "Super User - SCRIPE";
            changed = true;
        }
        if (role.NameAr != "المدير الأعلى - SCRIPE")
        {
            role.NameAr = "المدير الأعلى - SCRIPE";
            changed = true;
        }
        if (!role.IsTenantSuperUser)
        {
            role.IsTenantSuperUser = true;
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

    private static async Task<Guid> EnsureScripeBootstrapUserUnlockedAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        Guid superRoleId,
        string hashedPassword,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var user = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == scripeTenantId
                    && (
                        a.Username == InternalTenantConstants.ScripeTenantUsername
                        || a.Email == InternalTenantConstants.DefaultScripeTenantUserEmail
                        || (a.IsProtected && a.IsSuperUser)
                    ),
                ct
            );

        if (user is null)
        {
            user = new global::Identity.Domain.Entities.User
            {
                Id = Guid.NewGuid(),
                Username = InternalTenantConstants.ScripeTenantUsername,
                Email = InternalTenantConstants.DefaultScripeTenantUserEmail,
                FirstName = "SCRIPE",
                LastName = "User",
                PhoneNumber = "+201000000100",
                PasswordHash = hashedPassword,
                MustChangePassword = false,
                TenantId = scripeTenantId,
                IsSuperUser = false,
                IsProtected = true,
                IsLastSuperUserInTenant = true,
                IsActive = true,
                IsDeleted = false,
                IsAccountActivated = true,
                StaffCode = "#SCR-HQ-001",
                ClubAffiliation = "SCRIPE Internal HQ",
                ActiveBranchName = "Cairo HQ & Showcase Hub",
                CreatedAt = utcNow.AddMonths(-12),
            };
            await context.Users.AddAsync(user, ct);
        }
        else
        {
            user.PasswordHash = hashedPassword;
            user.MustChangePassword = false;
            user.IsActive = true;
            user.IsDeleted = false;
            user.DeletedAt = null;
            user.IsAccountActivated = true;
            user.IsProtected = true;
            user.IsLastSuperUserInTenant = true;
            user.FailedLoginAttempts = 0;
            user.LockoutEnd = null;
        }

        await context.SaveChangesAsync(ct);

        var hasRole = await context
            .UserRoles.IgnoreQueryFilters()
            .AnyAsync(
                ar =>
                    ar.UserId == user.Id
                    && ar.RoleId == superRoleId
                    && ar.TenantId == scripeTenantId
                    && !ar.IsDeleted,
                ct
            );

        if (!hasRole)
        {
            await context.UserRoles.AddAsync(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    UserId = user.Id,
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

        return user.Id;
    }

    private static async Task UnlockScripeBootstrapUserInDevAsync(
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

        var existingScripeUser = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == scripeTenantId.Value
                    && (
                        a.Username == InternalTenantConstants.ScripeTenantUsername
                        || a.Email == InternalTenantConstants.DefaultScripeTenantUserEmail
                        || (a.IsProtected && a.IsSuperUser)
                    ),
                ct
            );

        if (existingScripeUser is null)
            return;

        existingScripeUser.PasswordHash = hashedPassword;
        existingScripeUser.MustChangePassword = false;
        existingScripeUser.IsActive = true;
        existingScripeUser.IsDeleted = false;
        existingScripeUser.DeletedAt = null;
        existingScripeUser.IsAccountActivated = true;
        existingScripeUser.IsProtected = true;
        existingScripeUser.IsLastSuperUserInTenant = true;
        existingScripeUser.FailedLoginAttempts = 0;
        existingScripeUser.LockoutEnd = null;
        await context.SaveChangesAsync(ct);

        logger.LogInformation(
            "Unlocked SCRIPE internal user '{Username}' for local development UAT login",
            existingScripeUser.Username
        );
    }
}
