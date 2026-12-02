using Core.Domain.ReferenceData;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Idempotent startup seeder for SCRIPE's sovereign internal company tenant (<c>SCRIPE</c>),
/// tenant settings, super-admin role (<c>T_SCRIPE_SA</c>), and isolated bootstrap administrator
/// (<c>scripeadmin</c>).
/// </summary>
public static partial class ScripeInternalTenantSeeder
{
    /// <summary>
    /// Ensures the SCRIPE internal tenant, unlimited quota settings, <c>T_SCRIPE_SA</c> role,
    /// and initial <c>scripeadmin</c> account exist without overwriting operator customizations
    /// or requiring bootstrap secrets after initial provisioning.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="passwordHasher">Password hashing service for initial bootstrap credential creation.</param>
    /// <param name="configuration">Optional configuration source for initial bootstrap overrides.</param>
    /// <param name="hostEnvironment">Optional host environment metadata.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous synchronization operation.</returns>
    public static async Task SyncAsync(
        IdentityDbContext context,
        IPasswordHasher passwordHasher,
        IConfiguration? configuration,
        IHostEnvironment? hostEnvironment,
        ILogger logger,
        CancellationToken ct = default
    )
    {
        var scripeTenantId = await EnsureTenantAsync(context, logger, ct);
        await EnsureTenantSettingsAsync(context, scripeTenantId, ct);
        var roleId = await EnsureSuperAdminRoleAsync(context, scripeTenantId, logger, ct);
        var adminId = await EnsureBootstrapAdminAsync(
            context,
            scripeTenantId,
            passwordHasher,
            configuration,
            hostEnvironment,
            logger,
            ct
        );
        await EnsureAdminRoleAssignmentAsync(context, scripeTenantId, adminId, roleId, logger, ct);
    }

    private static async Task<Guid> EnsureTenantAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenant = await context
            .Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode, ct);

        if (tenant is null)
        {
            var tenantId = Guid.NewGuid();
            tenant = new Tenant
            {
                Id = tenantId,
                Code = InternalTenantConstants.ScripeTenantCode,
                Name = InternalTenantConstants.ScripeTenantName,
                Kind = TenantKind.Internal,
                CountryCode = InternalTenantConstants.ScripeCountryCode,
                TimeZone = InternalTenantConstants.ScripeTimeZone,
                EditionName = InternalTenantConstants.ScripeInternalEditionName,
                IsActive = true,
                IsDeleted = false,
                IsSuspended = false,
                ParentTenantId = null,
                HierarchyLevel = 0,
                HierarchyPath = $"/{tenantId}/",
                CreatedAt = DateTime.UtcNow,
            };

            await context.Tenants.AddAsync(tenant, ct);
            await SaveAndClearAsync(context, ct);
            logger.LogInformation(
                "Provisioned SCRIPE internal tenant (Id={Id}, Code={Code})",
                tenantId,
                InternalTenantConstants.ScripeTenantCode
            );
            return tenantId;
        }

        if (tenant.Kind != TenantKind.Internal)
        {
            logger.LogWarning(
                "Repairing structural drift on SCRIPE tenant (Id={Id}, Code={Code}): resetting Kind from {OldKind} to {NewKind}.",
                tenant.Id,
                InternalTenantConstants.ScripeTenantCode,
                tenant.Kind,
                TenantKind.Internal
            );
            tenant.Kind = TenantKind.Internal;
        }

        var existingId = tenant.Id;
        if (!tenant.IsActive)
            tenant.IsActive = true;
        if (tenant.IsDeleted)
        {
            tenant.IsDeleted = false;
            tenant.DeletedAt = null;
        }
        if (tenant.IsSuspended)
            tenant.Reactivate();
        if (string.IsNullOrWhiteSpace(tenant.CountryCode))
            tenant.CountryCode = InternalTenantConstants.ScripeCountryCode;
        if (string.IsNullOrWhiteSpace(tenant.TimeZone))
            tenant.TimeZone = InternalTenantConstants.ScripeTimeZone;
        if (
            !string.Equals(
                tenant.EditionName,
                InternalTenantConstants.ScripeInternalEditionName,
                StringComparison.Ordinal
            )
        )
        {
            tenant.EditionName = InternalTenantConstants.ScripeInternalEditionName;
        }

        await SaveAndClearAsync(context, ct);
        return existingId;
    }

    private static async Task EnsureTenantSettingsAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        CancellationToken ct
    )
    {
        var settings = await context
            .TenantSettings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.TenantId == scripeTenantId, ct);

        if (settings is null)
        {
            await context.TenantSettings.AddAsync(
                new TenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = scripeTenantId,
                    MaxAdmins = -1,
                    MaxRoles = -1,
                    MaxSubTenants = -1,
                    PasswordMinLength = 12,
                    PasswordRequireUppercase = true,
                    PasswordRequireNumber = true,
                    PasswordRequireSpecial = true,
                    LoginLockoutThreshold = 3,
                    AuditRetentionDays = 365,
                    IsActive = true,
                    IsDeleted = false,
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
            await SaveAndClearAsync(context, ct);
            return;
        }

        if (settings.MaxAdmins != -1)
            settings.MaxAdmins = -1;
        if (settings.MaxRoles != -1)
            settings.MaxRoles = -1;
        if (settings.MaxSubTenants != -1)
            settings.MaxSubTenants = -1;
        if (!settings.IsActive)
            settings.IsActive = true;
        if (settings.IsDeleted)
        {
            settings.IsDeleted = false;
            settings.DeletedAt = null;
        }

        await SaveAndClearAsync(context, ct);
    }

    private static async Task<Guid> EnsureSuperAdminRoleAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        ILogger logger,
        CancellationToken ct
    )
    {
        var role = await context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                r =>
                    r.TenantId == scripeTenantId
                    && r.Code == InternalTenantConstants.ScripeTenantSuperAdminRoleCode,
                ct
            );

        if (role is null)
        {
            role = new Role
            {
                Id = Guid.NewGuid(),
                NameEn = "Super Admin - SCRIPE",
                NameAr = "المدير الأعلى - SCRIPE",
                Code = InternalTenantConstants.ScripeTenantSuperAdminRoleCode,
                DescriptionEn = "Full operational control within SCRIPE internal workspace",
                DescriptionAr = "صلاحيات الإدارة الكاملة لمساحة عمل سكرايب الداخلية",
                TenantId = scripeTenantId,
                IsTenantSuperAdmin = true,
                IsSystem = true,
                IsDeletable = false,
                IsPermissionLocked = true,
                IsActive = true,
                IsDeleted = false,
                Priority = 0,
                DefaultLandingTarget = "overview",
                IsLandingEnforced = false,
                CreatedAt = DateTime.UtcNow,
            };

            await context.Roles.AddAsync(role, ct);
            await SaveAndClearAsync(context, ct);

            logger.LogInformation(
                "Provisioned SCRIPE internal super-admin role '{RoleCode}' (Id={Id})",
                role.Code,
                role.Id
            );
            return role.Id;
        }

        var roleChanged = false;
        if (!role.IsTenantSuperAdmin)
        {
            role.IsTenantSuperAdmin = true;
            roleChanged = true;
        }
        if (!role.IsSystem)
        {
            role.IsSystem = true;
            roleChanged = true;
        }
        if (role.IsDeletable)
        {
            role.IsDeletable = false;
            roleChanged = true;
        }
        if (!role.IsPermissionLocked)
        {
            role.IsPermissionLocked = true;
            roleChanged = true;
        }
        if (!role.IsActive)
        {
            role.IsActive = true;
            roleChanged = true;
        }
        if (role.IsDeleted)
        {
            role.IsDeleted = false;
            role.DeletedAt = null;
            roleChanged = true;
        }
        if (role.Priority != 0)
        {
            role.Priority = 0;
            roleChanged = true;
        }
        if (string.IsNullOrWhiteSpace(role.DefaultLandingTarget))
        {
            role.DefaultLandingTarget = "overview";
            roleChanged = true;
        }
        if (roleChanged)
        {
            role.AdvanceRowVersion();
        }

        var roleId = role.Id;
        await SaveAndClearAsync(context, ct);
        return roleId;
    }

    private static async Task SaveAndClearAsync(IdentityDbContext context, CancellationToken ct)
    {
        if (context.ChangeTracker.HasChanges())
        {
            await context.SaveChangesAsync(ct);
        }

        context.ChangeTracker.Clear();
    }
}
