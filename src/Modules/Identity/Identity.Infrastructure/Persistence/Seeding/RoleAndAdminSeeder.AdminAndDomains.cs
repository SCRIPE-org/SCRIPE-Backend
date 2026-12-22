using Core.Domain.ReferenceData;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Default super-administrator provisioning and system tenant domain synchronization.
/// </summary>
public static partial class RoleAndAdminSeeder
{
    private static async Task EnsureSuperAdminUserAsync(
        IdentityDbContext context,
        IPasswordHasher passwordHasher,
        Guid superAdminRoleId,
        ILogger logger,
        CancellationToken ct,
        Microsoft.Extensions.Configuration.IConfiguration? configuration = null,
        IHostEnvironment? hostEnvironment = null
    )
    {
        var existingAdmin = await context
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == null
                    && (
                        a.Username == InternalTenantConstants.PlatformSuperAdminUsername
                        || a.Email == InternalTenantConstants.PlatformSuperAdminEmail
                        || (a.IsSuperAdmin && a.IsProtected)
                    ),
                ct
            );

        Guid adminId;

        if (existingAdmin == null)
        {
            logger.LogWarning("Super admin user 'superadmin' missing — recreating...");

            var (initialPassword, mustChangePassword) =
                BootstrapCredentialPolicy.ResolveBootstrapPassword(
                    configuration,
                    hostEnvironment,
                    "SCRIPE_SUPERADMIN_INITIAL_PASSWORD",
                    "SeedDatabase:SuperAdminInitialPassword",
                    "SuperAdmin"
                );

            var newAdmin = new global::Identity.Domain.Entities.User
            {
                Id = Guid.NewGuid(),
                Username = InternalTenantConstants.PlatformSuperAdminUsername,
                PasswordHash = passwordHasher.Hash(initialPassword),
                MustChangePassword = mustChangePassword,
                FirstName = "Super",
                LastName = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                TenantId = null,
                IsSuperAdmin = true,
                IsProtected = true,
                Email = InternalTenantConstants.PlatformSuperAdminEmail,
                PhoneNumber = "+201555186702",
                IsAccountActivated = true,
            };
            await context.Users.AddAsync(newAdmin, ct);
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            adminId = newAdmin.Id;
            logger.LogInformation("Super admin user recreated (Id={Id})", adminId);
        }
        else
        {
            adminId = existingAdmin.Id;
        }

        // Ensure admin has the SYSTEM_SUPER_ADMIN role
        var hasRole = await context
            .Set<UserRole>()
            .AsNoTracking()
            .AnyAsync(ar => ar.AdminId == adminId && ar.RoleId == superAdminRoleId, ct);

        if (!hasRole)
        {
            logger.LogWarning("Super admin missing SYSTEM_SUPER_ADMIN role assignment — fixing...");

            await context
                .Set<UserRole>()
                .AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = adminId,
                        RoleId = superAdminRoleId,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                    },
                    ct
                );
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            logger.LogInformation("Role assignment fixed for super admin");
        }
    }

    private static async Task EnsureTenantDomainsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenants = await context
            .Tenants.IgnoreQueryFilters()
            .Where(t => !t.IsDeleted && t.IsActive)
            .ToListAsync(ct);

        if (tenants.Count == 0)
            return;

        var addedCount = 0;
        foreach (var tenant in tenants)
        {
            var sub = tenant.Code.Trim().ToLowerInvariant();
            var primaryDomain = $"{sub}.admin.scripe.org";

            // Remove any other auto-generated or stray domains for this tenant
            var extraneousDomains = await context
                .TenantDomains.IgnoreQueryFilters()
                .Where(td =>
                    td.TenantId == tenant.Id && td.Domain != primaryDomain && td.Type == "auto"
                )
                .ToListAsync(ct);

            if (extraneousDomains.Count > 0)
            {
                context.TenantDomains.RemoveRange(extraneousDomains);
                logger.LogInformation(
                    "Cleaned {Count} non-standard domain(s) for tenant {Code}",
                    extraneousDomains.Count,
                    tenant.Code
                );
            }

            var existingAutoDomain = await context
                .TenantDomains.IgnoreQueryFilters()
                .FirstOrDefaultAsync(td => td.Domain == primaryDomain, ct);

            if (existingAutoDomain == null)
            {
                var autoDomain = new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenant.Id,
                    Domain = primaryDomain,
                    Type = "auto",
                    IsPrimary = true,
                    IsVerified = true,
                    VerifiedAt = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow,
                };
                await context.TenantDomains.AddAsync(autoDomain, ct);
                addedCount++;
            }
            else
            {
                existingAutoDomain.IsPrimary = true;
                existingAutoDomain.IsVerified = true;
                existingAutoDomain.IsDeleted = false;
                existingAutoDomain.DeletedAt = null;
            }
        }

        if (addedCount > 0)
        {
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();
            logger.LogInformation(
                "Self-healed {Count} missing tenant auto subdomain(s)",
                addedCount
            );
        }
    }
}
