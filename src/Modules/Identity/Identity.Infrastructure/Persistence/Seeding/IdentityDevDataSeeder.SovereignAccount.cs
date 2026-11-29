using System.Security.Cryptography;
using System.Text;
using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Sovereign executive account security profile, workspace preferences, and tenant-scoped governance seeding.
/// Zero hardcoded fallback PINs, fake FIDO2 passkeys, self-delegations, or fabricated external IPs are seeded.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedSovereignAccountWorldDataAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        await PurgeStaleSovereignArtifactsAsync(context, logger, ct);

        var platformSuperAdminId = await ResolvePlatformSuperAdminIdAsync(context, ct);
        var targetAdmins = new List<(Guid AdminId, Guid? TenantId, string StaffCode)>
        {
            (DevSeedConstants.AhlySuperAdminId, DevSeedConstants.AhlyTenantId, "#SCR-AHLY-01"),
            (DevSeedConstants.CitySuperAdminId, DevSeedConstants.CityTenantId, "#SCR-CITY-01"),
            (
                DevSeedConstants.ArabContractorsSuperAdminId,
                DevSeedConstants.ArabContractorsTenantId,
                "#SCR-ACFC-01"
            ),
        };
        if (platformSuperAdminId != Guid.Empty)
        {
            targetAdmins.Insert(0, (platformSuperAdminId, null, "#SCR-SOV-001"));
        }

        foreach (var target in targetAdmins)
        {
            var admin = await context
                .Admins.IgnoreQueryFilters()
                .Include(a => a.Tenant)
                .FirstOrDefaultAsync(a => a.Id == target.AdminId, ct);

            if (admin is null)
                continue;

            var tenantLabel =
                target.TenantId == null
                    ? "SCRIPE Platform Root"
                    : (admin.Tenant?.Name ?? "Enterprise Organization");

            if (string.IsNullOrWhiteSpace(admin.StaffCode))
            {
                admin.StaffCode = target.StaffCode;
                admin.Bio = "Enterprise B2B Operations & Multi-Branch Governance Administrator.";
                admin.ClubAffiliation = tenantLabel;
                admin.ActiveBranchName =
                    target.TenantId == null ? null : $"{tenantLabel} Headquarters";
                admin.IsAvailableForOperations = true;
            }

            var existingProfile = await context
                .AdminSecurityProfiles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.AdminId == target.AdminId, ct);

            if (existingProfile is null)
            {
                string? supportPin = null;
                DateTime? supportPinExpiry = null;
                if (target.TenantId.HasValue)
                {
                    var pin = RandomNumberGenerator.GetInt32(100000, 1000000);
                    supportPin = $"{pin / 1000:000}-{pin % 1000:000}";
                    supportPinExpiry = DateTime.UtcNow.AddHours(12);
                }

                await context.AdminSecurityProfiles.AddAsync(
                    new AdminSecurityProfile
                    {
                        Id = Guid.NewGuid(),
                        AdminId = target.AdminId,
                        TenantId = target.TenantId,
                        AllowedCidrsJson = "[\"0.0.0.0/0\"]",
                        SupportVerificationPin = supportPin,
                        SupportPinExpiresAtUtc = supportPinExpiry,
                    },
                    ct
                );
            }
            else if (target.TenantId == null && existingProfile.SupportVerificationPin is not null)
            {
                existingProfile.SupportVerificationPin = null;
                existingProfile.SupportPinExpiresAtUtc = null;
            }
            else if (
                target.TenantId.HasValue
                && string.Equals(
                    existingProfile.SupportVerificationPin,
                    "842-910",
                    StringComparison.Ordinal
                )
            )
            {
                var pin = RandomNumberGenerator.GetInt32(100000, 1000000);
                existingProfile.SupportVerificationPin = $"{pin / 1000:000}-{pin % 1000:000}";
                existingProfile.SupportPinExpiresAtUtc = DateTime.UtcNow.AddHours(12);
            }

            if (
                !await context
                    .AdminPreferences.IgnoreQueryFilters()
                    .AnyAsync(p => p.AdminId == target.AdminId, ct)
            )
            {
                await context.AdminPreferences.AddAsync(
                    new AdminPreference
                    {
                        Id = Guid.NewGuid(),
                        AdminId = target.AdminId,
                        TenantId = target.TenantId,
                        SchemaVersion = 5,
                        ThemeMode = "dark",
                        AccentHue = "lime",
                        InterfaceDensity = "comfortable",
                        PrivacyBlurEnabled = false,
                        ReducedMotionEnabled = false,
                        AriaVerbosity = "standard",
                        TypographyScale = 100,
                        LanguageCode = "en",
                        OperatingTimezone = "UTC",
                        NumeralSystem = "latn",
                        CalendarSystem = "gregory",
                        FirstDayOfWeek = "saturday",
                    },
                    ct
                );
            }

            // Seed delegation ONLY when a real different active colleague exists in the exact same scope.
            if (
                !await context
                    .AdminDelegations.IgnoreQueryFilters()
                    .AnyAsync(
                        d =>
                            !d.IsDeleted
                            && d.PrincipalAdminId == target.AdminId
                            && d.DelegateAdminId != target.AdminId,
                        ct
                    )
            )
            {
                var colleague = await context
                    .Admins.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(a =>
                        !a.IsDeleted
                        && a.IsActive
                        && a.Id != target.AdminId
                        && (
                            target.TenantId == null
                                ? a.TenantId == null
                                : a.TenantId == target.TenantId
                        )
                    )
                    .OrderBy(a => a.CreatedAt)
                    .FirstOrDefaultAsync(ct);

                if (colleague is not null)
                {
                    var colleagueName = $"{colleague.FirstName} {colleague.LastName}".Trim();
                    if (string.IsNullOrWhiteSpace(colleagueName))
                        colleagueName = colleague.Username;

                    await context.AdminDelegations.AddAsync(
                        new AdminDelegation
                        {
                            Id = Guid.NewGuid(),
                            PrincipalAdminId = target.AdminId,
                            DelegateAdminId = colleague.Id,
                            DelegateDisplayName = colleagueName,
                            TenantId = target.TenantId,
                            DelegationType = "VacationActingAs",
                            GrantedScopesJson = "[\"admins.view\"]",
                            StartsAtUtc = DateTime.UtcNow.AddDays(-1),
                            ExpiresAtUtc = DateTime.UtcNow.AddDays(5),
                            Justification = "Executive Operations Coverage Delegation",
                        },
                        ct
                    );
                }
            }

            if (
                !await context
                    .PersonalAccessTokens.IgnoreQueryFilters()
                    .AnyAsync(t => t.AdminId == target.AdminId && !t.IsDeleted, ct)
            )
            {
                var rawDevToken =
                    $"scr_pat_{Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant()}";
                var prefix = $"{rawDevToken[..14]}...";
                var hashHex = Convert
                    .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawDevToken)))
                    .ToLowerInvariant();

                await context.PersonalAccessTokens.AddAsync(
                    new PersonalAccessToken
                    {
                        Id = Guid.NewGuid(),
                        AdminId = target.AdminId,
                        TenantId = target.TenantId,
                        Name = "Enterprise BI Read-Only Sync CLI",
                        TokenPrefix = prefix,
                        TokenHash = hashHex,
                        ScopesJson = "[\"admins.view\"]",
                        ExpiresAtUtc = DateTime.UtcNow.AddMonths(6),
                        LastUsedAtUtc = null,
                        LastUsedIp = null,
                        CreatedAt = DateTime.UtcNow.AddDays(-7),
                    },
                    ct
                );
            }

            await SeedSovereignNotificationsAsync(context, target.AdminId, target.TenantId, ct);
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded Enterprise Account Console entities for dev administrators");
    }
}
