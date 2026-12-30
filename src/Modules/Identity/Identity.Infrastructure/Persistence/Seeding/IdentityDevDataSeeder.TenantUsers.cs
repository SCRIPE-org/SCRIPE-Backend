using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Tenant-scoped core and pending operator account seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task<Guid> SeedTenantCoreUsersAsync(
        IdentityDbContext context,
        TenantContentConfig tc,
        Guid superRoleId,
        Guid venueMgrRoleId,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        // ── 3. Users for Tenant ──
        // 1. ACTIVATED Super User
        var existingSuperUser = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.Id == tc.SuperUserId
                    || a.Username == $"{tc.Code.ToLower()}_admin"
                    || (a.TenantId == tc.TenantId && a.Email == tc.UserEmail),
                ct
            );
        Guid actualSuperUserId;
        if (existingSuperUser == null)
        {
            var user = new global::Identity.Domain.Entities.User
            {
                Id = tc.SuperUserId,
                Username = $"{tc.Code.ToLower()}_admin",
                Email = tc.UserEmail,
                FirstName = tc.UserFirst,
                LastName = tc.UserLast,
                PhoneNumber = "+201011112222",
                PasswordHash = hashedPassword,
                TenantId = tc.TenantId,
                IsSuperUser = false,
                IsProtected = true,
                IsActive = true,
                IsAccountActivated = true,
                FailedLoginAttempts = 0,
                LastLoginAt = DateTime.UtcNow.AddHours(-3),
                CreatedAt = DateTime.UtcNow.AddMonths(-10),
            };
            await context.Users.AddAsync(user, ct);
            await context.SaveChangesAsync(ct);
            actualSuperUserId = user.Id;

            await context.UserRoles.AddAsync(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    UserId = user.Id,
                    RoleId = superRoleId,
                    TenantId = tc.TenantId,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = user.CreatedAt,
                },
                ct
            );
            await context.SaveChangesAsync(ct);

            logger.LogInformation(
                "Seeded Activated Tenant User: {Email} for {Code} with password 'P@ssw0rd'",
                tc.UserEmail,
                tc.Code
            );
        }
        else
        {
            existingSuperUser.PasswordHash = hashedPassword;
            existingSuperUser.IsActive = true;
            existingSuperUser.IsAccountActivated = true;
            existingSuperUser.IsProtected = true;
            actualSuperUserId = existingSuperUser.Id;
            await context.SaveChangesAsync(ct);

            if (
                !await context
                    .UserRoles.IgnoreQueryFilters()
                    .AnyAsync(ar => ar.UserId == actualSuperUserId && ar.RoleId == superRoleId, ct)
            )
            {
                await context.UserRoles.AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = actualSuperUserId,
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

        // 2. UNACTIVATED / PENDING SETUP User (for testing activation & invite resend)
        var existingPending = await context
            .Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a =>
                    a.Id == tc.PendingUserId
                    || a.Username == $"{tc.Code.ToLower()}assistant"
                    || (a.TenantId == tc.TenantId && a.Email == tc.PendingEmail),
                ct
            );
        if (existingPending == null)
        {
            var pendingUser = new global::Identity.Domain.Entities.User
            {
                Id = tc.PendingUserId,
                Username = $"{tc.Code.ToLower()}assistant",
                Email = tc.PendingEmail,
                FirstName = tc.PendingFirst,
                LastName = tc.PendingLast,
                PhoneNumber = "+201099998888",
                PasswordHash = hashedPassword,
                TenantId = tc.TenantId,
                IsSuperUser = false,
                IsProtected = false,
                IsActive = false,
                IsAccountActivated = false,
                MustChangePassword = true,
                AccountSetupTokenHash = "dev_pending_setup_token_hash_value_123456",
                AccountSetupTokenExpiry = DateTime.UtcNow.AddDays(7),
                FailedLoginAttempts = 0,
                CreatedAt = DateTime.UtcNow.AddDays(-2),
            };
            await context.Users.AddAsync(pendingUser, ct);
            await context.SaveChangesAsync(ct);

            await context.UserRoles.AddAsync(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    UserId = pendingUser.Id,
                    RoleId = venueMgrRoleId,
                    TenantId = tc.TenantId,
                    InheritToChildren = false,
                    IsActive = true,
                    CreatedAt = pendingUser.CreatedAt,
                },
                ct
            );
            await context.SaveChangesAsync(ct);

            logger.LogInformation(
                "Seeded Pending/Inactive User: {Email} for {Code} (Awaiting account setup/invite)",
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
                    .UserRoles.IgnoreQueryFilters()
                    .AnyAsync(
                        ar => ar.UserId == existingPending.Id && ar.RoleId == venueMgrRoleId,
                        ct
                    )
            )
            {
                await context.UserRoles.AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = existingPending.Id,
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
        return actualSuperUserId;
    }
}
