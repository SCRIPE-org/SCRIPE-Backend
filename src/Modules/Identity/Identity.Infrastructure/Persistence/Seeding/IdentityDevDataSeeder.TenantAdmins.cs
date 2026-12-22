using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Tenant-scoped core and pending administrator account seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task<Guid> SeedTenantCoreAdminsAsync(
        IdentityDbContext context,
        TenantContentConfig tc,
        Guid superRoleId,
        Guid venueMgrRoleId,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        // ── 3. Admins for Tenant ──
        // 1. ACTIVATED Super Admin
        var existingSuperAdmin = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.Id == tc.SuperAdminId
                    || a.Username == $"{tc.Code.ToLower()}admin"
                    || (a.TenantId == tc.TenantId && a.Email == tc.AdminEmail),
                ct
            );
        Guid actualSuperAdminId;
        if (existingSuperAdmin == null)
        {
            var admin = new global::Identity.Domain.Entities.User
            {
                Id = tc.SuperAdminId,
                Username = $"{tc.Code.ToLower()}admin",
                Email = tc.AdminEmail,
                FirstName = tc.AdminFirst,
                LastName = tc.AdminLast,
                PhoneNumber = "+201011112222",
                PasswordHash = hashedPassword,
                TenantId = tc.TenantId,
                IsSuperAdmin = false,
                IsProtected = true,
                IsActive = true,
                IsAccountActivated = true,
                FailedLoginAttempts = 0,
                LastLoginAt = DateTime.UtcNow.AddHours(-3),
                CreatedAt = DateTime.UtcNow.AddMonths(-10),
            };
            await context.Users.AddAsync(admin, ct);
            await context.SaveChangesAsync(ct);
            actualSuperAdminId = admin.Id;

            await context.AdminRoles.AddAsync(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = admin.Id,
                    RoleId = superRoleId,
                    TenantId = tc.TenantId,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = admin.CreatedAt,
                },
                ct
            );
            await context.SaveChangesAsync(ct);

            logger.LogInformation(
                "Seeded Activated Tenant Admin: {Email} for {Code} with password 'P@ssw0rd'",
                tc.AdminEmail,
                tc.Code
            );
        }
        else
        {
            existingSuperAdmin.PasswordHash = hashedPassword;
            existingSuperAdmin.IsActive = true;
            existingSuperAdmin.IsAccountActivated = true;
            existingSuperAdmin.IsProtected = true;
            actualSuperAdminId = existingSuperAdmin.Id;
            await context.SaveChangesAsync(ct);

            if (
                !await context
                    .AdminRoles.IgnoreQueryFilters()
                    .AnyAsync(
                        ar => ar.AdminId == actualSuperAdminId && ar.RoleId == superRoleId,
                        ct
                    )
            )
            {
                await context.AdminRoles.AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = actualSuperAdminId,
                        RoleId = superRoleId,
                        TenantId = tc.TenantId,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-10),
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);
            }
        }

        // 2. UNACTIVATED / PENDING SETUP Admin (for testing activation & invite resend)
        var existingPending = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.Id == tc.PendingAdminId
                    || a.Username == $"{tc.Code.ToLower()}assistant"
                    || (a.TenantId == tc.TenantId && a.Email == tc.PendingEmail),
                ct
            );
        if (existingPending == null)
        {
            var pendingAdmin = new global::Identity.Domain.Entities.User
            {
                Id = tc.PendingAdminId,
                Username = $"{tc.Code.ToLower()}assistant",
                Email = tc.PendingEmail,
                FirstName = tc.PendingFirst,
                LastName = tc.PendingLast,
                PhoneNumber = "+201099998888",
                PasswordHash = hashedPassword,
                TenantId = tc.TenantId,
                IsSuperAdmin = false,
                IsProtected = false,
                IsActive = false,
                IsAccountActivated = false,
                MustChangePassword = true,
                AccountSetupTokenHash = "dev_pending_setup_token_hash_value_123456",
                AccountSetupTokenExpiry = DateTime.UtcNow.AddDays(7),
                FailedLoginAttempts = 0,
                CreatedAt = DateTime.UtcNow.AddDays(-2),
            };
            await context.Users.AddAsync(pendingAdmin, ct);
            await context.SaveChangesAsync(ct);

            await context.AdminRoles.AddAsync(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = pendingAdmin.Id,
                    RoleId = venueMgrRoleId,
                    TenantId = tc.TenantId,
                    InheritToChildren = false,
                    IsActive = true,
                    CreatedAt = pendingAdmin.CreatedAt,
                },
                ct
            );
            await context.SaveChangesAsync(ct);

            logger.LogInformation(
                "Seeded Pending/Inactive Admin: {Email} for {Code} (Awaiting account setup/invite)",
                tc.PendingEmail,
                tc.Code
            );
        }
        else
        {
            existingPending.PasswordHash = hashedPassword;
            existingPending.IsActive = false;
            existingPending.IsAccountActivated = false;
            existingPending.IsProtected = false;
            existingPending.MustChangePassword = true;
            existingPending.AccountSetupTokenHash = "dev_pending_setup_token_hash_value_123456";
            existingPending.AccountSetupTokenExpiry = DateTime.UtcNow.AddDays(7);
            await context.SaveChangesAsync(ct);

            if (
                !await context
                    .AdminRoles.IgnoreQueryFilters()
                    .AnyAsync(
                        ar => ar.AdminId == existingPending.Id && ar.RoleId == venueMgrRoleId,
                        ct
                    )
            )
            {
                await context.AdminRoles.AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = existingPending.Id,
                        RoleId = venueMgrRoleId,
                        TenantId = tc.TenantId,
                        InheritToChildren = false,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-9),
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);
            }
        }
        return actualSuperAdminId;
    }
}
