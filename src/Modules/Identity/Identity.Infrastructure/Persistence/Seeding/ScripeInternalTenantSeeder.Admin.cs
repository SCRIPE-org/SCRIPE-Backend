using Core.Domain.ReferenceData;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Bootstrap administrator provisioning and role-assignment partial for
/// <see cref="ScripeInternalTenantSeeder"/>.
/// </summary>
public static partial class ScripeInternalTenantSeeder
{
    private const string EmailEnvVar = "SCRIPE_TENANT_ADMIN_EMAIL";
    private const string EmailConfigKey = "SeedDatabase:ScripeTenantAdminEmail";
    private const string PasswordEnvVar = "SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD";
    private const string PasswordConfigKey = "SeedDatabase:ScripeTenantAdminInitialPassword";

    private static async Task<Guid> EnsureBootstrapAdminAsync(
        IdentityDbContext context,
        IPasswordHasher passwordHasher,
        IConfiguration? configuration,
        IHostEnvironment? hostEnvironment,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingAdmin = await context
            .Admins.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == InternalTenantConstants.ScripeTenantId
                    && (
                        a.Id == InternalTenantConstants.ScripeTenantAdminId
                        || a.Username == InternalTenantConstants.ScripeTenantAdminUsername
                    ),
                ct
            );

        if (existingAdmin is not null)
        {
            return existingAdmin.Id;
        }

        var email = await ResolveAndValidateDistinctEmailAsync(context, configuration, ct);
        var (initialPassword, mustChangePassword) =
            BootstrapCredentialPolicy.ResolveBootstrapPassword(
                configuration,
                hostEnvironment,
                PasswordEnvVar,
                PasswordConfigKey,
                "SCRIPE internal tenant admin"
            );

        var newAdmin = new Admin
        {
            Id = InternalTenantConstants.ScripeTenantAdminId,
            Username = InternalTenantConstants.ScripeTenantAdminUsername,
            Email = email,
            PasswordHash = passwordHasher.Hash(initialPassword),
            MustChangePassword = mustChangePassword,
            FirstName = "SCRIPE",
            LastName = "Admin",
            TenantId = InternalTenantConstants.ScripeTenantId,
            IsSuperAdmin = false,
            IsProtected = true,
            IsLastSuperAdminInTenant = true,
            IsActive = true,
            IsDeleted = false,
            IsAccountActivated = true,
            CreatedAt = DateTime.UtcNow,
        };

        await context.Admins.AddAsync(newAdmin, ct);
        await SaveAndClearAsync(context, ct);

        logger.LogInformation(
            "Provisioned SCRIPE internal tenant bootstrap admin '{Username}' (Id={Id}, MustChangePassword={MustChangePassword})",
            newAdmin.Username,
            newAdmin.Id,
            newAdmin.MustChangePassword
        );
        return newAdmin.Id;
    }

    private static async Task<string> ResolveAndValidateDistinctEmailAsync(
        IdentityDbContext context,
        IConfiguration? configuration,
        CancellationToken ct
    )
    {
        var configuredEmail = BootstrapCredentialPolicy.ResolveSetting(
            configuration,
            EmailEnvVar,
            EmailConfigKey
        );

        var email = BootstrapCredentialPolicy.NormalizeAndValidateEmail(
            configuredEmail ?? InternalTenantConstants.DefaultScripeTenantAdminEmail,
            $"'{EmailEnvVar}' / '{EmailConfigKey}'"
        );

        if (
            string.Equals(
                email,
                InternalTenantConstants.PlatformSuperAdminEmail,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            throw new InvalidOperationException(
                $"SCRIPE internal tenant admin email cannot match platform root superadmin email '{InternalTenantConstants.PlatformSuperAdminEmail}'."
            );
        }

        var collidesWithPlatformAdmin = await context
            .Admins.IgnoreQueryFilters()
            .AnyAsync(a => a.TenantId == null && a.Email.ToLower() == email, ct);

        if (collidesWithPlatformAdmin)
        {
            throw new InvalidOperationException(
                "SCRIPE internal tenant admin email cannot match any existing platform-level administrator email."
            );
        }

        return email;
    }

    private static async Task EnsureAdminRoleAssignmentAsync(
        IdentityDbContext context,
        Guid adminId,
        Guid roleId,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingLink = await context
            .AdminRoles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                ar =>
                    ar.AdminId == adminId
                    && ar.RoleId == roleId
                    && ar.TenantId == InternalTenantConstants.ScripeTenantId,
                ct
            );

        if (existingLink is null)
        {
            await context.AdminRoles.AddAsync(
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = roleId,
                    TenantId = InternalTenantConstants.ScripeTenantId,
                    InheritToChildren = true,
                    IsActive = true,
                    IsDeleted = false,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
            await SaveAndClearAsync(context, ct);

            logger.LogInformation(
                "Assigned role {RoleId} to SCRIPE internal tenant admin {AdminId}",
                roleId,
                adminId
            );
            return;
        }

        if (existingLink.IsDeleted || !existingLink.IsActive)
        {
            existingLink.IsDeleted = false;
            existingLink.DeletedAt = null;
            existingLink.IsActive = true;
            await SaveAndClearAsync(context, ct);
            return;
        }

        context.ChangeTracker.Clear();
    }
}
