using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Platform-level development operator account provisioning and platform super-user ID
/// resolution for development seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedPlatformUsersAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var (superUserId, opsUserId, auditorUserId, supportUserId) =
            await EnsurePlatformUsersAsync(context, hashedPassword, logger, ct);
        await AssignPlatformRolesAndGroupsAsync(
            context,
            superUserId,
            opsUserId,
            auditorUserId,
            supportUserId,
            ct
        );
        await UnlockScripeBootstrapUserInDevAsync(context, hashedPassword, logger, ct);
    }

    private static async Task<(
        Guid SuperUserId,
        Guid OpsUserId,
        Guid AuditorUserId,
        Guid SupportUserId
    )> EnsurePlatformUsersAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingSuper = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == null
                    && (
                        a.Username == InternalTenantConstants.PlatformSuperUsername
                        || a.Email == InternalTenantConstants.PlatformSuperUserEmail
                        || a.Email == "superadmin@scripe-dev.local"
                        || (a.IsSuperUser && a.IsProtected)
                    ),
                ct
            );
        Guid superUserId;
        if (existingSuper == null)
        {
            var superUser = new global::Identity.Domain.Entities.User
            {
                Id = Guid.NewGuid(),
                Username = "superadmin",
                Email = "superadmin@scripe-dev.local",
                FirstName = "Platform",
                LastName = "SuperUser",
                PhoneNumber = "+201000000001",
                PasswordHash = hashedPassword,
                MustChangePassword = false,
                TenantId = null,
                IsSuperUser = true,
                IsProtected = true,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-12),
            };
            await context.Users.AddAsync(superUser, ct);
            superUserId = superUser.Id;
            logger.LogInformation("Seeded Platform SuperUser (superadmin@scripe-dev.local)");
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
            superUserId = existingSuper.Id;
        }

        var existingOps = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == null
                    && (
                        a.Id == DevSeedConstants.PlatformOpsUserId
                        || a.Username == "opsuser"
                        || a.Email == "opsadmin@scripe-dev.local"
                    ),
                ct
            );
        Guid opsUserId;
        if (existingOps == null)
        {
            var opsUser = new global::Identity.Domain.Entities.User
            {
                Id = DevSeedConstants.PlatformOpsUserId,
                Username = "opsuser",
                Email = "opsadmin@scripe-dev.local",
                FirstName = "Platform",
                LastName = "Operations",
                PhoneNumber = "+201000000002",
                PasswordHash = hashedPassword,
                MustChangePassword = false,
                TenantId = null,
                IsSuperUser = true,
                IsProtected = false,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            };
            await context.Users.AddAsync(opsUser, ct);
            opsUserId = opsUser.Id;
            logger.LogInformation("Seeded Platform OpsUser (opsadmin@scripe-dev.local)");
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
            opsUserId = existingOps.Id;
        }

        var existingAuditor = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == null
                    && (a.Id == DevSeedConstants.PlatformAuditorUserId || a.Username == "auditor"),
                ct
            );
        Guid auditorUserId;
        if (existingAuditor == null)
        {
            var auditorUser = new global::Identity.Domain.Entities.User
            {
                Id = DevSeedConstants.PlatformAuditorUserId,
                Username = "auditor",
                Email = "auditor@scripe-dev.local",
                FirstName = "Security",
                LastName = "Auditor",
                PhoneNumber = "+201000000003",
                PasswordHash = hashedPassword,
                MustChangePassword = false,
                TenantId = null,
                IsSuperUser = false,
                IsProtected = false,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-3),
            };
            await context.Users.AddAsync(auditorUser, ct);
            auditorUserId = auditorUser.Id;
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
            auditorUserId = existingAuditor.Id;
        }

        var existingSupport = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == null
                    && (
                        a.Id == DevSeedConstants.PlatformSupportUserId
                        || a.Username == "platformsupport"
                    ),
                ct
            );
        Guid supportUserId;
        if (existingSupport == null)
        {
            var supportUser = new global::Identity.Domain.Entities.User
            {
                Id = DevSeedConstants.PlatformSupportUserId,
                Username = "platformsupport",
                Email = "platform.support@scripe-dev.local",
                FirstName = "Layla",
                LastName = "Tarek",
                PhoneNumber = "+201000000004",
                PasswordHash = hashedPassword,
                MustChangePassword = false,
                TenantId = null,
                IsSuperUser = false,
                IsProtected = false,
                IsActive = true,
                IsAccountActivated = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-3),
            };
            await context.Users.AddAsync(supportUser, ct);
            supportUserId = supportUser.Id;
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
            supportUserId = existingSupport.Id;
        }

        await context.SaveChangesAsync(ct);
        return (superUserId, opsUserId, auditorUserId, supportUserId);
    }

    private static async Task<Guid> ResolvePlatformSuperUserIdAsync(
        IdentityDbContext context,
        CancellationToken ct
    ) =>
        await context
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a =>
                !a.IsDeleted
                && a.TenantId == null
                && (
                    a.Username == InternalTenantConstants.PlatformSuperUsername
                    || a.Email == InternalTenantConstants.PlatformSuperUserEmail
                    || a.Email == "superadmin@scripe-dev.local"
                    || (a.IsSuperUser && a.IsProtected)
                )
            )
            .OrderBy(a => a.CreatedAt)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync(ct)
        ?? Guid.Empty;
}
