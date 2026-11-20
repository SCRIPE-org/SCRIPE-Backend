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
        var admin = await context
            .Admins.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                a =>
                    a.Id == Core.Infrastructure.Architecture.DevSeedConstants.PlatformSuperAdminId
                    || a.Username == "superadmin"
                    || a.Email == "admin-seif@scripe.org",
                ct
            );

        Guid adminId;

        if (admin == null)
        {
            logger.LogWarning("Super admin user 'superadmin' missing — recreating...");

            var initialPassword =
                Environment.GetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD")
                ?? configuration?["SCRIPE_SUPERADMIN_INITIAL_PASSWORD"]
                ?? configuration?["SeedDatabase:SuperAdminInitialPassword"];

            var usedDevFallback = false;
            if (string.IsNullOrWhiteSpace(initialPassword))
            {
                // SEC-10: fail closed in EVERY non-Development environment (Production, Staging,
                // UAT, unset). Only an explicit Development host may fall back to the local dev
                // bootstrap password, and it must force a password change on first sign-in.
                var envName =
                    hostEnvironment?.EnvironmentName
                    ?? configuration?["ASPNETCORE_ENVIRONMENT"]
                    ?? configuration?["DOTNET_ENVIRONMENT"]
                    ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                    ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

                var isDevelopment =
                    (hostEnvironment?.IsDevelopment() == true)
                    || string.Equals(envName, "Development", StringComparison.OrdinalIgnoreCase);

                if (!isDevelopment)
                {
                    throw new InvalidOperationException(
                        "Initial SuperAdmin credentials must be configured via environment variable 'SCRIPE_SUPERADMIN_INITIAL_PASSWORD' or 'SeedDatabase:SuperAdminInitialPassword' when seeding a fresh production environment. All non-Development environments (including Staging and UAT) fail closed."
                    );
                }

                initialPassword = "P@ssw0rd";
                usedDevFallback = true;
            }

            var newAdmin = new Admin
            {
                Id = Core.Infrastructure.Architecture.DevSeedConstants.PlatformSuperAdminId,
                Username = "superadmin",
                PasswordHash = passwordHasher.Hash(initialPassword),
                MustChangePassword = usedDevFallback,
                FirstName = "Super",
                LastName = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                TenantId = null,
                IsSuperAdmin = true,
                IsProtected = true,
                Email = "admin-seif@scripe.org",
                PhoneNumber = "+201555186702",
                IsAccountActivated = true,
            };
            await context.Admins.AddAsync(newAdmin, ct);
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            adminId = newAdmin.Id;
            logger.LogInformation("Super admin user recreated (Id={Id})", adminId);
        }
        else
        {
            adminId = admin.Id;
        }

        // Ensure admin has the SYSTEM_SUPER_ADMIN role
        var hasRole = await context
            .Set<AdminRole>()
            .AsNoTracking()
            .AnyAsync(ar => ar.AdminId == adminId && ar.RoleId == superAdminRoleId, ct);

        if (!hasRole)
        {
            logger.LogWarning("Super admin missing SYSTEM_SUPER_ADMIN role assignment — fixing...");

            await context
                .Set<AdminRole>()
                .AddAsync(
                    new AdminRole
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
