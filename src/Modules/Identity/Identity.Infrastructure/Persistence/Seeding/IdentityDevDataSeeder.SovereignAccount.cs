using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Sovereign executive account security profile, hardware passkey, and workspace pin seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedSovereignAccountWorldDataAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var targetAdmins = new (Guid AdminId, Guid? TenantId, string StaffCode)[]
        {
            (DevSeedConstants.PlatformSuperAdminId, null, "#SCR-SOV-001"),
            (DevSeedConstants.AhlySuperAdminId, DevSeedConstants.AhlyTenantId, "#SCR-AHLY-01"),
            (DevSeedConstants.CitySuperAdminId, DevSeedConstants.CityTenantId, "#SCR-CITY-01"),
        };

        foreach (var target in targetAdmins)
        {
            var admin = await context
                .Admins.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.Id == target.AdminId, ct);

            if (admin is null)
                continue;

            if (string.IsNullOrWhiteSpace(admin.StaffCode))
            {
                admin.StaffCode = target.StaffCode;
                admin.Bio = "Enterprise B2B Operations & Multi-Branch Governance Administrator.";
                admin.ClubAffiliation =
                    target.TenantId == null ? "SCRIPE Platform Root" : "Al-Ahly Sporting Club";
                admin.ActiveBranchName =
                    target.TenantId == null ? "Global Control Plane" : "Gezira Headquarters";
                admin.IsAvailableForOperations = true;
            }

            if (
                !await context
                    .AdminSecurityProfiles.IgnoreQueryFilters()
                    .AnyAsync(s => s.AdminId == target.AdminId, ct)
            )
            {
                await context.AdminSecurityProfiles.AddAsync(
                    new AdminSecurityProfile
                    {
                        Id = Guid.NewGuid(),
                        AdminId = target.AdminId,
                        TenantId = target.TenantId,
                        AllowedCidrsJson = "[\"0.0.0.0/0\"]",
                        SupportVerificationPin = "842-910",
                        SupportPinExpiresAtUtc = DateTime.UtcNow.AddHours(12),
                    },
                    ct
                );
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
                        SchemaVersion = 4,
                        ThemeMode = "dark",
                        AccentHue = "lime",
                        InterfaceDensity = "comfortable",
                        PrivacyBlurEnabled = false,
                        ReducedMotionEnabled = false,
                        AriaVerbosity = "standard",
                        TypographyScale = 100,
                        LanguageCode = "en",
                        OperatingTimezone = "Africa/Cairo",
                        NumeralSystem = "latn",
                        CalendarSystem = "gregory",
                        FirstDayOfWeek = "saturday",
                    },
                    ct
                );
            }

            if (
                !await context
                    .AdminDelegations.IgnoreQueryFilters()
                    .AnyAsync(d => d.PrincipalAdminId == target.AdminId, ct)
            )
            {
                await context.AdminDelegations.AddAsync(
                    new AdminDelegation
                    {
                        Id = Guid.NewGuid(),
                        PrincipalAdminId = target.AdminId,
                        DelegateAdminId = target.AdminId,
                        DelegateDisplayName = "Designated Operations Deputy",
                        TenantId = target.TenantId,
                        DelegationType = "VacationActingAs",
                        GrantedScopesJson = "[\"venue.bookings.read\",\"crm.leads.read\"]",
                        StartsAtUtc = DateTime.UtcNow.AddDays(-1),
                        ExpiresAtUtc = DateTime.UtcNow.AddDays(5),
                        Justification = "Executive Summit Out-of-Office Delegation",
                    },
                    ct
                );
            }

            if (
                !await context
                    .AdminPasskeys.IgnoreQueryFilters()
                    .AnyAsync(p => p.AdminId == target.AdminId, ct)
            )
            {
                await context.AdminPasskeys.AddRangeAsync(
                    new[]
                    {
                        new AdminPasskey
                        {
                            Id = Guid.NewGuid(),
                            AdminId = target.AdminId,
                            CredentialId = $"cred_apple_{target.AdminId.ToString("N")[..12]}",
                            PublicKey =
                                "pQECAyYgASFYIJV8SovereignPasskeyAppleTouchIdPublicKeyMaterial2026==",
                            SignatureCounter = 142,
                            Aaguid = "adce0002-35ac-4a43-a094-012444265000",
                            DeviceName = "Executive MacBook Pro M4 (Touch ID)",
                            AttestationType = "direct",
                            Transports = "internal,hybrid",
                            LastUsedAt = DateTime.UtcNow.AddMinutes(-25),
                            IsDiscoverable = true,
                            CreatedAt = DateTime.UtcNow.AddMonths(-3),
                        },
                        new AdminPasskey
                        {
                            Id = Guid.NewGuid(),
                            AdminId = target.AdminId,
                            CredentialId = $"cred_yubi_{target.AdminId.ToString("N")[..12]}",
                            PublicKey =
                                "pQECAyYgASFYIJV8SovereignPasskeyYubiKey5NfcPublicKeyMaterial2026==",
                            SignatureCounter = 64,
                            Aaguid = "2fc0579f-8113-47ea-b116-bb5a8db9202a",
                            DeviceName = "YubiKey 5C NFC FIPS (Hardware Security Key)",
                            AttestationType = "enterprise",
                            Transports = "usb,nfc",
                            LastUsedAt = DateTime.UtcNow.AddDays(-2),
                            IsDiscoverable = true,
                            CreatedAt = DateTime.UtcNow.AddMonths(-5),
                        },
                    },
                    ct
                );
            }

            if (
                !await context
                    .PersonalAccessTokens.IgnoreQueryFilters()
                    .AnyAsync(t => t.AdminId == target.AdminId, ct)
            )
            {
                var prefix = $"scr_pat_{target.AdminId.ToString("N")[..6]}...";
                await context.PersonalAccessTokens.AddAsync(
                    new PersonalAccessToken
                    {
                        Id = Guid.NewGuid(),
                        AdminId = target.AdminId,
                        TenantId = target.TenantId,
                        Name = "Enterprise ERP & BI Analytics Sync CLI",
                        TokenPrefix = prefix,
                        TokenHash = $"sha256_pat_hash_{target.AdminId.ToString("N")}",
                        ScopesJson = "[\"identity:read\",\"crm:read\",\"venue:read\"]",
                        ExpiresAtUtc = DateTime.UtcNow.AddMonths(6),
                        LastUsedAtUtc = DateTime.UtcNow.AddHours(-1),
                        LastUsedIp = "197.38.14.88",
                        CreatedAt = DateTime.UtcNow.AddMonths(-1),
                    },
                    ct
                );
            }
            await SeedSovereignNotificationsAsync(context, target.AdminId, target.TenantId, ct);
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "Seeded Enterprise Account Console v4.0 entities for dev administrators"
        );
    }
}
