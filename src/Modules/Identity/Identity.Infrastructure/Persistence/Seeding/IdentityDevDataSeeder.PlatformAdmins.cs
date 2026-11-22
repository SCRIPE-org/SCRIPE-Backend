using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Platform-level development administrator account provisioning and development password rotation
/// unlocking for <c>superadmin</c> and <c>scripeadmin</c>.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedPlatformAdminsAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var (superAdminId, opsAdminId, auditorAdminId, supportAdminId) =
            await EnsurePlatformAdminsAsync(context, hashedPassword, logger, ct);
        await AssignPlatformRolesAndGroupsAsync(
            context,
            superAdminId,
            opsAdminId,
            auditorAdminId,
            supportAdminId,
            ct
        );
        await UnlockScripeBootstrapAdminInDevAsync(context, hashedPassword, logger, ct);
    }

    private static async Task<(
        Guid SuperAdminId,
        Guid OpsAdminId,
        Guid AuditorAdminId,
        Guid SupportAdminId
    )> EnsurePlatformAdminsAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingSuper = await context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == null
                    && (
                        a.Username == InternalTenantConstants.PlatformSuperAdminUsername
                        || a.Email == InternalTenantConstants.PlatformSuperAdminEmail
                        || a.Email == "superadmin@scripe-dev.local"
                        || (a.IsSuperAdmin && a.IsProtected)
                    ),
                ct
            );
        Guid superAdminId;
        if (existingSuper == null)
        {
            var superAdmin = new Admin
            {
                Id = Guid.NewGuid(),
                Username = "superadmin",
                Email = "superadmin@scripe-dev.local",
                FirstName = "Platform",
                LastName = "SuperAdmin",
                PhoneNumber = "+201000000001",
                PasswordHash = hashedPassword,
                MustChangePassword = false,
                TenantId = null,
                IsSuperAdmin = true,
                IsProtected = true,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-12),
            };
            await context.Admins.AddAsync(superAdmin, ct);
            superAdminId = superAdmin.Id;
            logger.LogInformation("Seeded Platform SuperAdmin (superadmin@scripe-dev.local)");
        }
        else
        {
            existingSuper.PasswordHash = hashedPassword;
            existingSuper.MustChangePassword = false;
            existingSuper.IsActive = true;
            existingSuper.IsAccountActivated = true;
            existingSuper.IsProtected = true;
            existingSuper.FailedLoginAttempts = 0;
            existingSuper.LockoutEnd = null;
            superAdminId = existingSuper.Id;
        }

        var existingOps = await context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == null
                    && (
                        a.Id == DevSeedConstants.PlatformOpsAdminId
                        || a.Username == "opsadmin"
                        || a.Email == "opsadmin@scripe-dev.local"
                    ),
                ct
            );
        Guid opsAdminId;
        if (existingOps == null)
        {
            var opsAdmin = new Admin
            {
                Id = DevSeedConstants.PlatformOpsAdminId,
                Username = "opsadmin",
                Email = "opsadmin@scripe-dev.local",
                FirstName = "Platform",
                LastName = "Operations",
                PhoneNumber = "+201000000002",
                PasswordHash = hashedPassword,
                MustChangePassword = false,
                TenantId = null,
                IsSuperAdmin = true,
                IsProtected = false,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            };
            await context.Admins.AddAsync(opsAdmin, ct);
            opsAdminId = opsAdmin.Id;
            logger.LogInformation("Seeded Platform OpsAdmin (opsadmin@scripe-dev.local)");
        }
        else
        {
            existingOps.PasswordHash = hashedPassword;
            existingOps.MustChangePassword = false;
            existingOps.IsActive = true;
            existingOps.IsAccountActivated = true;
            existingOps.IsProtected = false;
            existingOps.FailedLoginAttempts = 0;
            existingOps.LockoutEnd = null;
            opsAdminId = existingOps.Id;
        }

        var existingAuditor = await context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == null
                    && (a.Id == DevSeedConstants.PlatformAuditorAdminId || a.Username == "auditor"),
                ct
            );
        Guid auditorAdminId;
        if (existingAuditor == null)
        {
            var auditorAdmin = new Admin
            {
                Id = DevSeedConstants.PlatformAuditorAdminId,
                Username = "auditor",
                Email = "auditor@scripe-dev.local",
                FirstName = "Security",
                LastName = "Auditor",
                PhoneNumber = "+201000000003",
                PasswordHash = hashedPassword,
                MustChangePassword = false,
                TenantId = null,
                IsSuperAdmin = false,
                IsProtected = false,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-3),
            };
            await context.Admins.AddAsync(auditorAdmin, ct);
            auditorAdminId = auditorAdmin.Id;
            logger.LogInformation("Seeded Platform Auditor (auditor@scripe-dev.local)");
        }
        else
        {
            existingAuditor.PasswordHash = hashedPassword;
            existingAuditor.MustChangePassword = false;
            existingAuditor.IsActive = true;
            existingAuditor.IsAccountActivated = true;
            existingAuditor.IsProtected = false;
            existingAuditor.FailedLoginAttempts = 0;
            existingAuditor.LockoutEnd = null;
            auditorAdminId = existingAuditor.Id;
        }

        var existingSupport = await context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == null
                    && (
                        a.Id == DevSeedConstants.PlatformSupportAdminId
                        || a.Username == "platformsupport"
                    ),
                ct
            );
        Guid supportAdminId;
        if (existingSupport == null)
        {
            var supportAdmin = new Admin
            {
                Id = DevSeedConstants.PlatformSupportAdminId,
                Username = "platformsupport",
                Email = "platform.support@scripe-dev.local",
                FirstName = "Layla",
                LastName = "Tarek",
                PhoneNumber = "+201000000004",
                PasswordHash = hashedPassword,
                MustChangePassword = false,
                TenantId = null,
                IsSuperAdmin = false,
                IsProtected = false,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-3),
            };
            await context.Admins.AddAsync(supportAdmin, ct);
            supportAdminId = supportAdmin.Id;
            logger.LogInformation(
                "Seeded Platform Support Specialist (platform.support@scripe-dev.local)"
            );
        }
        else
        {
            existingSupport.PasswordHash = hashedPassword;
            existingSupport.MustChangePassword = false;
            existingSupport.IsActive = true;
            existingSupport.IsAccountActivated = true;
            existingSupport.IsProtected = false;
            existingSupport.FailedLoginAttempts = 0;
            existingSupport.LockoutEnd = null;
            supportAdminId = existingSupport.Id;
        }

        await context.SaveChangesAsync(ct);
        return (superAdminId, opsAdminId, auditorAdminId, supportAdminId);
    }

    private static async Task<Guid> ResolvePlatformSuperAdminIdAsync(
        IdentityDbContext context,
        CancellationToken ct
    ) =>
        await context
            .Admins.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a =>
                !a.IsDeleted
                && a.TenantId == null
                && (
                    a.Username == InternalTenantConstants.PlatformSuperAdminUsername
                    || a.Email == InternalTenantConstants.PlatformSuperAdminEmail
                    || a.Email == "superadmin@scripe-dev.local"
                    || (a.IsSuperAdmin && a.IsProtected)
                )
            )
            .OrderBy(a => a.CreatedAt)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync(ct)
        ?? Guid.Empty;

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
            .Admins.IgnoreQueryFilters()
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
