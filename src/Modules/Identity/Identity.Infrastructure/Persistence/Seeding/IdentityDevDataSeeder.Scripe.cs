using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development dogfooding provisioning for the sovereign <c>SCRIPE</c> internal tenant,
/// primary subdomain, and tenant branding/security settings.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedScripeInternalDogfoodingAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var utcNow = DateTime.UtcNow;

        var scripeTenantId = await EnsureScripeInternalTenantAndSettingsAsync(context, utcNow, ct);
        await EnsureScripePrimaryDomainAsync(context, scripeTenantId, utcNow, ct);
        var superRoleId = await EnsureScripeSuperAdminRoleAsync(
            context,
            scripeTenantId,
            utcNow,
            ct
        );
        var scripeAdminId = await EnsureScripeBootstrapAdminUnlockedAsync(
            context,
            scripeTenantId,
            superRoleId,
            hashedPassword,
            utcNow,
            ct
        );

        var allPermissions = await context.Permissions.AsNoTracking().ToListAsync(ct);
        var tenantEligiblePerms = allPermissions
            .Where(IsScripeInternalEligiblePermission)
            .GroupBy(p => p.Id)
            .Select(g => g.First())
            .ToList();
        var disallowedPermIds = allPermissions
            .Where(p => !IsScripeInternalEligiblePermission(p))
            .Select(p => p.Id)
            .ToHashSet();

        await SyncScripeTenantPermissionsAndSuperRoleAsync(
            context,
            scripeTenantId,
            superRoleId,
            scripeAdminId,
            tenantEligiblePerms,
            disallowedPermIds,
            utcNow,
            ct
        );

        var rolesByCode = await EnsureScripeRbacRolesAndPermissionsAsync(
            context,
            scripeTenantId,
            tenantEligiblePerms,
            disallowedPermIds,
            utcNow,
            logger,
            ct
        );

        await SeedScripeInternalWorkspaceEntryPoliciesAsync(
            context,
            rolesByCode,
            logger,
            ct
        );

        var groupsByCode = await SeedScripeInternalUserGroupsAsync(
            context,
            scripeTenantId,
            rolesByCode,
            utcNow,
            logger,
            ct
        );

        await SeedScripeInternalStaffAsync(
            context,
            scripeTenantId,
            rolesByCode,
            groupsByCode,
            hashedPassword,
            utcNow,
            logger,
            ct
        );

        logger.LogInformation(
            "Seeded SCRIPE internal tenant 16-role RBAC matrix, 10 user groups, and active permissions"
        );
    }

    private static async Task<Guid> EnsureScripeInternalTenantAndSettingsAsync(
        IdentityDbContext context,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var tenant = await context
            .Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode, ct);

        var scripeTenantId = tenant?.Id ?? Guid.NewGuid();

        if (tenant is null)
        {
            tenant = new Tenant
            {
                Id = scripeTenantId,
                Code = InternalTenantConstants.ScripeTenantCode,
                Name = InternalTenantConstants.ScripeTenantName,
                Description = "SCRIPE Internal Sovereign Workspace & Product Dogfooding HQ",
                Address = "Cairo Technology & Sports Innovation Hub, Egypt",
                Kind = TenantKind.Internal,
                CountryCode = InternalTenantConstants.ScripeCountryCode,
                TimeZone = InternalTenantConstants.ScripeTimeZone,
                EditionName = InternalTenantConstants.ScripeInternalEditionName,
                IsActive = true,
                IsDeleted = false,
                IsSuspended = false,
                ParentTenantId = null,
                HierarchyLevel = 0,
                HierarchyPath = $"/{scripeTenantId}/",
                CreatedAt = utcNow.AddMonths(-12),
            };
            await context.Tenants.AddAsync(tenant, ct);
        }
        else
        {
            tenant.Kind = TenantKind.Internal;
            tenant.IsActive = true;
            tenant.IsDeleted = false;
            tenant.DeletedAt = null;
            if (tenant.IsSuspended)
                tenant.Reactivate();
            if (string.IsNullOrWhiteSpace(tenant.CountryCode))
                tenant.CountryCode = InternalTenantConstants.ScripeCountryCode;
            if (string.IsNullOrWhiteSpace(tenant.TimeZone))
                tenant.TimeZone = InternalTenantConstants.ScripeTimeZone;
            if (string.IsNullOrWhiteSpace(tenant.Description))
                tenant.Description = "SCRIPE Internal Sovereign Workspace & Product Dogfooding HQ";
            if (string.IsNullOrWhiteSpace(tenant.Address))
                tenant.Address = "Cairo Technology & Sports Innovation Hub, Egypt";
            tenant.EditionName = InternalTenantConstants.ScripeInternalEditionName;
        }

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
                    VenueOperatorScopeMode = VenueOperatorScopeMode.TenantWide,
                    CompanyName = "SCRIPE Technologies SAE",
                    PrimaryColor = "#84CC16",
                    SecondaryColor = "#0F172A",
                    LoginHeadline = "SCRIPE Internal Operations OS",
                    LoginSubtitle = "Commercial Revenue Pipeline & Showcase Arena",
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
                    CreatedAt = utcNow.AddMonths(-12),
                },
                ct
            );
        }
        else
        {
            settings.MaxAdmins = -1;
            settings.MaxRoles = -1;
            settings.MaxSubTenants = -1;
            settings.PasswordMinLength = Math.Max(settings.PasswordMinLength, 12);
            settings.PasswordRequireUppercase = true;
            settings.PasswordRequireNumber = true;
            settings.PasswordRequireSpecial = true;
            settings.IsActive = true;
            settings.IsDeleted = false;
            settings.DeletedAt = null;
            if (string.IsNullOrWhiteSpace(settings.CompanyName))
                settings.CompanyName = "SCRIPE Technologies SAE";
            if (string.IsNullOrWhiteSpace(settings.PrimaryColor))
                settings.PrimaryColor = "#84CC16";
            if (string.IsNullOrWhiteSpace(settings.SecondaryColor))
                settings.SecondaryColor = "#0F172A";
            if (string.IsNullOrWhiteSpace(settings.LoginHeadline))
                settings.LoginHeadline = "SCRIPE Internal Operations OS";
            if (string.IsNullOrWhiteSpace(settings.LoginSubtitle))
                settings.LoginSubtitle = "Commercial Revenue Pipeline & Showcase Arena";
        }

        await context.SaveChangesAsync(ct);
        return scripeTenantId;
    }

    private static async Task EnsureScripePrimaryDomainAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var domain = await context
            .TenantDomains.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                td =>
                    td.TenantId == scripeTenantId
                    && td.Domain == InternalTenantConstants.ScripePrimarySubdomain,
                ct
            );

        if (domain is null)
        {
            var platformSuperAdminId = await ResolvePlatformSuperAdminIdAsync(context, ct);
            await context.TenantDomains.AddAsync(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = scripeTenantId,
                    Domain = InternalTenantConstants.ScripePrimarySubdomain,
                    Type = "auto",
                    IsPrimary = true,
                    IsVerified = true,
                    VerificationToken = $"nxr_{Guid.NewGuid():N}",
                    VerifiedAt = utcNow.AddMonths(-12),
                    CreatedBy = platformSuperAdminId == Guid.Empty ? null : platformSuperAdminId,
                    CreatedAt = utcNow.AddMonths(-12),
                },
                ct
            );
            await context.SaveChangesAsync(ct);
        }
        else if (domain.IsDeleted || !domain.IsPrimary || !domain.IsVerified)
        {
            domain.IsDeleted = false;
            domain.DeletedAt = null;
            domain.IsPrimary = true;
            domain.IsVerified = true;
            domain.VerifiedAt ??= utcNow.AddMonths(-12);
            await context.SaveChangesAsync(ct);
        }
    }
}
