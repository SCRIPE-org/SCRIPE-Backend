using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Platform-level development administrator account provisioning.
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
                    a.Id == DevSeedConstants.PlatformSuperAdminId
                    || a.Username == "superadmin"
                    || a.Email == "admin-seif@scripe.org"
                    || a.Email == "superadmin@scripe-dev.local",
                ct
            );
        Guid superAdminId;
        if (existingSuper == null)
        {
            var superAdmin = new Admin
            {
                Id = DevSeedConstants.PlatformSuperAdminId,
                Username = "superadmin",
                Email = "superadmin@scripe-dev.local",
                FirstName = "Platform",
                LastName = "SuperAdmin",
                PhoneNumber = "+201000000001",
                PasswordHash = hashedPassword,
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
            existingSuper.IsActive = true;
            existingSuper.IsAccountActivated = true;
            existingSuper.IsProtected = true;
            superAdminId = existingSuper.Id;
        }

        var existingOps = await context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.Id == DevSeedConstants.PlatformOpsAdminId
                    || a.Username == "opsadmin"
                    || a.Email == "opsadmin@scripe-dev.local",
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
            existingOps.IsActive = true;
            existingOps.IsAccountActivated = true;
            existingOps.IsProtected = false;
            opsAdminId = existingOps.Id;
        }

        var existingAuditor = await context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a => a.Id == DevSeedConstants.PlatformAuditorAdminId || a.Username == "auditor",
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
            existingAuditor.IsActive = true;
            existingAuditor.IsAccountActivated = true;
            existingAuditor.IsProtected = false;
            auditorAdminId = existingAuditor.Id;
        }

        var existingSupport = await context
            .Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.Id == DevSeedConstants.PlatformSupportAdminId
                    || a.Username == "platformsupport",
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
            existingSupport.IsActive = true;
            existingSupport.IsAccountActivated = true;
            existingSupport.IsProtected = false;
            supportAdminId = existingSupport.Id;
        }

        await context.SaveChangesAsync(ct);
        return (superAdminId, opsAdminId, auditorAdminId, supportAdminId);
    }
}
