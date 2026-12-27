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

        var platformSuperUserId = await ResolvePlatformSuperUserIdAsync(context, ct);
        var targetUsers = new List<(Guid UserId, Guid? TenantId, string StaffCode)>
        {
            (DevSeedConstants.AhlySuperUserId, DevSeedConstants.AhlyTenantId, "#SCR-AHLY-01"),
            (DevSeedConstants.CitySuperUserId, DevSeedConstants.CityTenantId, "#SCR-CITY-01"),
            (
                DevSeedConstants.ArabContractorsSuperUserId,
                DevSeedConstants.ArabContractorsTenantId,
                "#SCR-ACFC-01"
            ),
        };
        if (platformSuperUserId != Guid.Empty)
        {
            targetUsers.Insert(0, (platformSuperUserId, null, "#SCR-SOV-001"));
        }

        foreach (var target in targetUsers)
        {
            var user = await context
                .Users.IgnoreQueryFilters()
                .Include(a => a.Tenant)
                .FirstOrDefaultAsync(a => a.Id == target.UserId, ct);

            if (user is null)
                continue;

            var tenantLabel =
                target.TenantId == null
                    ? "SCRIPE Platform Root"
                    : (user.Tenant?.Name ?? "Enterprise Organization");

            if (string.IsNullOrWhiteSpace(user.StaffCode))
            {
                user.StaffCode = target.StaffCode;
                user.Bio = "Enterprise B2B Operations & Multi-Branch Governance Operator.";
                user.ClubAffiliation = tenantLabel;
                user.ActiveBranchName =
                    target.TenantId == null ? null : $"{tenantLabel} Headquarters";
                user.IsAvailableForOperations = true;
            }

            var existingProfile = await context
                .UserSecurityProfiles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.UserId == target.UserId, ct);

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

                await context.UserSecurityProfiles.AddAsync(
                    new UserSecurityProfile
                    {
                        Id = Guid.NewGuid(),
                        UserId = target.UserId,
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
                    .UserPreferences.IgnoreQueryFilters()
                    .AnyAsync(p => p.UserId == target.UserId, ct)
            )
            {
                await context.UserPreferences.AddAsync(
                    new UserPreference
                    {
                        Id = Guid.NewGuid(),
                        UserId = target.UserId,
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
                    .UserDelegations.IgnoreQueryFilters()
                    .AnyAsync(
                        d =>
                            !d.IsDeleted
                            && d.PrincipalUserId == target.UserId
                            && d.DelegateUserId != target.UserId,
                        ct
                    )
            )
            {
                var colleague = await context
                    .Users.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(a =>
                        !a.IsDeleted
                        && a.IsActive
                        && a.Id != target.UserId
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

                    await context.UserDelegations.AddAsync(
                        new UserDelegation
                        {
                            Id = Guid.NewGuid(),
                            PrincipalUserId = target.UserId,
                            DelegateUserId = colleague.Id,
                            DelegateDisplayName = colleagueName,
                            TenantId = target.TenantId,
                            DelegationType = "VacationActingAs",
                            GrantedScopesJson = "[\"users.view\"]",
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
                    .AnyAsync(t => t.UserId == target.UserId && !t.IsDeleted, ct)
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
                        UserId = target.UserId,
                        TenantId = target.TenantId,
                        Name = "Enterprise BI Read-Only Sync CLI",
                        TokenPrefix = prefix,
                        TokenHash = hashHex,
                        ScopesJson = "[\"users.view\"]",
                        ExpiresAtUtc = DateTime.UtcNow.AddMonths(6),
                        LastUsedAtUtc = null,
                        LastUsedIp = null,
                        CreatedAt = DateTime.UtcNow.AddDays(-7),
                    },
                    ct
                );
            }

            await SeedSovereignNotificationsAsync(context, target.UserId, target.TenantId, ct);
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded Enterprise Account Console entities for dev operators");
    }
}
