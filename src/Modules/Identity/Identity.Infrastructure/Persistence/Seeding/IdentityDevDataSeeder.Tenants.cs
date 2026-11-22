using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development tenant hierarchy provisioning and per-tenant settings initialization.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedTenantsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantDefinitions = GetTenantDefinitions();
        var platformSuperAdminId = await ResolvePlatformSuperAdminIdAsync(context, ct);

        foreach (var def in tenantDefinitions)
        {
            var existing = await context
                .Tenants.IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.Id == def.Id, ct);
            if (existing == null)
            {
                var tenant = new Tenant
                {
                    Id = def.Id,
                    Code = def.Code,
                    Name = def.Name,
                    Description = def.Description,
                    Address = def.Address,
                    CountryCode = def.CountryCode,
                    TimeZone = def.Timezone,
                    EditionName = def.EditionName,
                    ParentTenantId = null,
                    HierarchyLevel = 0,
                    HierarchyPath = $"/{def.Id}/",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-10),
                };
                await context.Tenants.AddAsync(tenant, ct);
                logger.LogInformation("Seeded Tenant: {Name} [{Code}]", def.Name, def.Code);
            }
            else
            {
                existing.CountryCode = def.CountryCode;
                existing.TimeZone = def.Timezone;
                existing.EditionName = def.EditionName;
            }

            var settings = await context
                .TenantSettings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.TenantId == def.Id, ct);
            if (settings == null)
            {
                settings = new TenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = def.Id,
                    VenueOperatorScopeMode = VenueOperatorScopeMode.TenantWide,
                    CompanyName = def.CompanyName,
                    PrimaryColor = def.PrimaryColor,
                    SecondaryColor = def.SecondaryColor,
                    LoginHeadline = def.LoginHeadline,
                    LoginSubtitle = def.LoginSubtitle,
                    LogoUrl = def.LogoUrl,
                    FaviconUrl = def.FaviconUrl,
                    TermsOfServiceUrl = def.TermsOfServiceUrl,
                    PrivacyPolicyUrl = def.PrivacyPolicyUrl,
                    IdentityProviderMode = def.IdentityProviderMode,
                    MaxAdmins = string.Equals(
                        def.EditionName,
                        "Enterprise",
                        StringComparison.OrdinalIgnoreCase
                    )
                        ? -1
                        : 50,
                    MaxRoles = 20,
                    PasswordMinLength = 8,
                    PasswordRequireUppercase = true,
                    PasswordRequireNumber = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-10),
                };
                await context.TenantSettings.AddAsync(settings, ct);
            }
            else
            {
                settings.CompanyName = def.CompanyName;
                settings.PrimaryColor = def.PrimaryColor;
                settings.SecondaryColor = def.SecondaryColor;
                settings.LoginHeadline = def.LoginHeadline;
                settings.LoginSubtitle = def.LoginSubtitle;
                settings.LogoUrl = def.LogoUrl;
                settings.FaviconUrl = def.FaviconUrl;
                settings.TermsOfServiceUrl = def.TermsOfServiceUrl;
                settings.PrivacyPolicyUrl = def.PrivacyPolicyUrl;
                settings.IdentityProviderMode = def.IdentityProviderMode;
                if (
                    string.Equals(def.EditionName, "Enterprise", StringComparison.OrdinalIgnoreCase)
                    && settings.MaxAdmins == 50
                )
                {
                    settings.MaxAdmins = -1;
                }
            }

            // ── Single Real Subdomain Mandate: {tenant_code}.admin.scripe.org ──
            var sub = def.Code.Trim().ToLowerInvariant();
            var realSubdomain = $"{sub}.admin.scripe.org";

            // Purge ANY non-canonical/dev/custom domains for this tenant
            var extraneousDomains = await context
                .TenantDomains.IgnoreQueryFilters()
                .Where(td => td.TenantId == def.Id && td.Domain != realSubdomain)
                .ToListAsync(ct);

            if (extraneousDomains.Count > 0)
            {
                context.TenantDomains.RemoveRange(extraneousDomains);
                logger.LogInformation(
                    "Purged {Count} non-standard domain(s) for tenant {Code}",
                    extraneousDomains.Count,
                    def.Code
                );
            }

            var existingDomain = await context
                .TenantDomains.IgnoreQueryFilters()
                .FirstOrDefaultAsync(td => td.TenantId == def.Id && td.Domain == realSubdomain, ct);

            if (existingDomain == null)
            {
                var tenantDomain = new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = def.Id,
                    Domain = realSubdomain,
                    Type = "auto",
                    IsPrimary = true,
                    IsVerified = true,
                    VerificationToken = $"nxr_{Guid.NewGuid():N}",
                    VerifiedAt = DateTime.UtcNow.AddMonths(-9),
                    CreatedBy = platformSuperAdminId == Guid.Empty ? null : platformSuperAdminId,
                    CreatedAt = DateTime.UtcNow.AddMonths(-10),
                };
                await context.TenantDomains.AddAsync(tenantDomain, ct);
                logger.LogInformation(
                    "Seeded Tenant Subdomain: {Domain} for {Code} (Primary=true, Type=auto)",
                    realSubdomain,
                    def.Code
                );
            }
            else
            {
                existingDomain.Domain = realSubdomain;
                existingDomain.Type = "auto";
                existingDomain.IsPrimary = true;
                existingDomain.IsVerified = true;
                existingDomain.VerifiedAt ??= DateTime.UtcNow.AddMonths(-9);
                existingDomain.IsDeleted = false;
                existingDomain.DeletedAt = null;
            }
        }

        await context.SaveChangesAsync(ct);
    }
}
