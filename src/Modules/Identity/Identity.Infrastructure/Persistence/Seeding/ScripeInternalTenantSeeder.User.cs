using Core.Domain.ReferenceData;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Bootstrap operator provisioning and role-assignment partial for
/// <see cref="ScripeInternalTenantSeeder"/>.
/// </summary>
public static partial class ScripeInternalTenantSeeder
{
    private const string EmailEnvVar = "SCRIPE_TENANT_USER_EMAIL";
    private const string EmailConfigKey = "SeedDatabase:ScripeTenantUserEmail";
    private const string PasswordEnvVar = "SCRIPE_TENANT_USER_INITIAL_PASSWORD";
    private const string PasswordConfigKey = "SeedDatabase:ScripeTenantUserInitialPassword";

    private static async Task<Guid> EnsureBootstrapUserAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        IPasswordHasher passwordHasher,
        IConfiguration? configuration,
        IHostEnvironment? hostEnvironment,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingUser = await context
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                a =>
                    a.TenantId == scripeTenantId
                    && (
                        a.Username == InternalTenantConstants.ScripeTenantUsername
                        || (a.IsProtected && a.IsLastSuperUserInTenant)
                    ),
                ct
            );

        if (existingUser is not null)
        {
            return existingUser.Id;
        }

        var email = await ResolveAndValidateDistinctEmailAsync(context, configuration, ct);
        var (initialPassword, mustChangePassword) =
            BootstrapCredentialPolicy.ResolveBootstrapPassword(
                configuration,
                hostEnvironment,
                PasswordEnvVar,
                PasswordConfigKey,
                "SCRIPE internal tenant user"
            );

        var newUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = InternalTenantConstants.ScripeTenantUsername,
            Email = email,
            PasswordHash = passwordHasher.Hash(initialPassword),
            MustChangePassword = mustChangePassword,
            FirstName = "SCRIPE",
            LastName = "User",
            TenantId = scripeTenantId,
            IsSuperUser = false,
            IsProtected = true,
            IsLastSuperUserInTenant = true,
            IsActive = true,
            IsDeleted = false,
            IsAccountActivated = true,
            CreatedAt = DateTime.UtcNow,
        };

        await context.Users.AddAsync(newUser, ct);
        await SaveAndClearAsync(context, ct);

        logger.LogInformation(
            "Provisioned SCRIPE internal tenant bootstrap user '{Username}' (Id={Id}, MustChangePassword={MustChangePassword})",
            newUser.Username,
            newUser.Id,
            newUser.MustChangePassword
        );
        return newUser.Id;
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
            configuredEmail ?? InternalTenantConstants.DefaultScripeTenantUserEmail,
            $"'{EmailEnvVar}' / '{EmailConfigKey}'"
        );

        if (
            string.Equals(
                email,
                InternalTenantConstants.PlatformSuperUserEmail,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            throw new InvalidOperationException(
                $"SCRIPE internal tenant user email cannot match platform root superadmin email '{InternalTenantConstants.PlatformSuperUserEmail}'."
            );
        }

        var collidesWithPlatformUser = await context
            .Users.IgnoreQueryFilters()
            .AnyAsync(a => a.TenantId == null && a.Email.ToLower() == email, ct);

        if (collidesWithPlatformUser)
        {
            throw new InvalidOperationException(
                "SCRIPE internal tenant user email cannot match any existing platform-level operator email."
            );
        }

        return email;
    }

    private static async Task EnsureUserRoleAssignmentAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        Guid userId,
        Guid roleId,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingLink = await context
            .UserRoles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                ar => ar.UserId == userId && ar.RoleId == roleId && ar.TenantId == scripeTenantId,
                ct
            );

        if (existingLink is null)
        {
            await context.UserRoles.AddAsync(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    RoleId = roleId,
                    TenantId = scripeTenantId,
                    InheritToChildren = true,
                    IsActive = true,
                    IsDeleted = false,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
            await SaveAndClearAsync(context, ct);

            logger.LogInformation(
                "Assigned role {RoleId} to SCRIPE internal tenant user {UserId}",
                roleId,
                userId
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
