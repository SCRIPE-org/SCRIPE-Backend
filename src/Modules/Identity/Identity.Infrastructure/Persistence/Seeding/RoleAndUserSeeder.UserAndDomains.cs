using Core.Domain.ReferenceData;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Default super-useristrator provisioning and system tenant domain synchronization.
/// </summary>
public static partial class RoleAndUserSeeder
{
    private static async Task EnsureSuperUserAsync(
        IdentityDbContext context,
        IPasswordHasher passwordHasher,
        Guid superUserRoleId,
        ILogger logger,
        CancellationToken ct,
        Microsoft.Extensions.Configuration.IConfiguration? configuration = null,
        IHostEnvironment? hostEnvironment = null
    )
    {
        var existingUser = await context
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == null
                    && (
                        a.Username == InternalTenantConstants.PlatformSuperUsername
                        || a.Email == InternalTenantConstants.PlatformSuperUserEmail
                        || (a.IsSuperUser && a.IsProtected)
                    ),
                ct
            );

        Guid userId;

        if (existingUser == null)
        {
            logger.LogWarning("Super user 'superadmin' missing — recreating...");

            var (initialPassword, mustChangePassword) =
                BootstrapCredentialPolicy.ResolveBootstrapPassword(
                    configuration,
                    hostEnvironment,
                    "SCRIPE_SUPERUSER_INITIAL_PASSWORD",
                    "SeedDatabase:SuperUserInitialPassword",
                    "SuperUser"
                );

            var newUser = new global::Identity.Domain.Entities.User
            {
                Id = Guid.NewGuid(),
                Username = InternalTenantConstants.PlatformSuperUsername,
                PasswordHash = passwordHasher.Hash(initialPassword),
                MustChangePassword = mustChangePassword,
                FirstName = "Super",
                LastName = "User",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                TenantId = null,
                IsSuperUser = true,
                IsProtected = true,
                Email = InternalTenantConstants.PlatformSuperUserEmail,
                PhoneNumber = "+201555186702",
                IsAccountActivated = true,
            };
            await context.Users.AddAsync(newUser, ct);
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            userId = newUser.Id;
            logger.LogInformation("Super user recreated (Id={Id})", userId);
        }
        else
        {
            userId = existingUser.Id;
        }

        // Ensure user has the SYSTEM_SUPER_USER role
        var hasRole = await context
            .Set<UserRole>()
            .AsNoTracking()
            .AnyAsync(ar => ar.UserId == userId && ar.RoleId == superUserRoleId, ct);

        if (!hasRole)
        {
            logger.LogWarning("Super user missing SYSTEM_SUPER_USER role assignment — fixing...");

            await context
                .Set<UserRole>()
                .AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = userId,
                        RoleId = superUserRoleId,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                    },
                    ct
                );
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            logger.LogInformation("Role assignment fixed for super user");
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
