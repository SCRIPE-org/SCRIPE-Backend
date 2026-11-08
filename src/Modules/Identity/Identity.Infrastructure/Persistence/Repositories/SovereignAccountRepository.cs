// FILE-EXCEPTION: file length
using System.Security.Cryptography;
using System.Text;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="ISovereignAccountRepository"/>.
/// Enforces strict admin-ownership filtering and provides deterministic baseline initialization.
/// </summary>
public sealed class SovereignAccountRepository : ISovereignAccountRepository
{
    private readonly IdentityDbContext _db;

    public SovereignAccountRepository(IdentityDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<AdminSecurityProfile> GetOrCreateSecurityProfileAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var profile = await _db.AdminSecurityProfiles
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.AdminId == adminId && !p.IsDeleted, ct);

        if (profile is not null)
        {
            if (string.IsNullOrEmpty(profile.SupportVerificationPin) || profile.SupportPinExpiresAtUtc < DateTime.UtcNow)
            {
                profile.SupportVerificationPin = GenerateDeterministicPin(adminId);
                profile.SupportPinExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
                await _db.SaveChangesAsync(ct);
            }
            return profile;
        }

        profile = new AdminSecurityProfile
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            TravelShieldEnabled = false,
            AllowedCidrsJson = "[\"196.219.0.0/16\",\"10.20.0.0/24\",\"172.16.10.0/24\"]",
            SigningKeyPublicPem = "-----BEGIN PUBLIC KEY-----\nMCowBQYDK2VwAyEA8xSovereignEd25519IdentitySealKey2026SCRIPE=\n-----END PUBLIC KEY-----",
            DigitalSealSvg = "SCRIPE-SOVEREIGN-SEAL-V3",
            SupportVerificationPin = GenerateDeterministicPin(adminId),
            SupportPinExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
            AiTelemetryConsentEnabled = true,
            CreatedAt = DateTime.UtcNow,
        };

        _db.AdminSecurityProfiles.Add(profile);
        await _db.SaveChangesAsync(ct);
        return profile;
    }

    /// <inheritdoc />
    public async Task<AdminPreference> GetOrCreatePreferenceAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var pref = await _db.AdminPreferences
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.AdminId == adminId && !p.IsDeleted, ct);

        if (pref is not null)
        {
            return pref;
        }

        pref = new AdminPreference
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            SchemaVersion = 3,
            ThemeMode = "dark",
            AccentHue = "signal-lime",
            InterfaceDensity = "comfortable",
            PrivacyBlurEnabled = false,
            SunlightModeEnabled = false,
            ColorBlindMode = "none",
            ReducedMotionEnabled = false,
            AriaVerbosity = "tactical",
            TypographyScale = 100,
            LanguageCode = "en",
            OperatingTimezone = "Africa/Cairo",
            NumeralSystem = "latn",
            CalendarSystem = "gregory",
            FirstDayOfWeek = "Saturday",
            TelemetryUnitSystem = "metric",
            TacticalIdentityJson = "{\"formation\":\"4-3-3\",\"pressingHeight\":78,\"buildUpStyle\":\"Possession Press\",\"preferredFoot\":\"Right\",\"mentality\":\"High-Octane Vertical\"}",
            AiCopilotPersonaJson = "{\"persona\":\"TacticalAnalyst\",\"vocabulary\":\"UEFA-Pro\",\"briefingTimeUtc\":\"06:30\",\"briefingEnabled\":true,\"weights\":{\"xg\":90,\"ppda\":85,\"sprintLoad\":80,\"medicalRisk\":95}}",
            NotificationMatrixJson = "{\"kickoffFocusMode\":true,\"quietHoursStart\":\"23:00\",\"quietHoursEnd\":\"07:00\",\"vipOverrideMedical\":true,\"vipOverridePresident\":true,\"channels\":{\"security\":[\"email\",\"inApp\",\"push\"],\"tactical\":[\"inApp\",\"push\"],\"medical\":[\"email\",\"inApp\",\"whatsapp\",\"push\"],\"commercial\":[\"email\",\"inApp\"]}}",
            LaunchpadHotkeysJson = "{\"commandBar\":\"Mod+K\",\"privacyBlur\":\"Alt+P\",\"saveChanges\":\"Mod+S\",\"tacticalBoard\":\"G then T\",\"medicalRoom\":\"G then M\"}",
            SavedPresetsJson = "[{\"id\":\"preset-1\",\"name\":\"First-Team High-Load Matchday\",\"module\":\"Football\",\"updatedAtUtc\":\"2026-11-01T09:00:00Z\"},{\"id\":\"preset-2\",\"name\":\"U19 Academy Trialists — Cairo Branch\",\"module\":\"Academy\",\"updatedAtUtc\":\"2026-11-04T14:30:00Z\"}]",
            ExpenseLedgerJson = "{\"corporateCardLast4\":\"8842\",\"cardHolder\":\"SOVEREIGN EXECUTIVE\",\"monthlyLimitUsd\":15000,\"facilityCreditBalanceUsd\":2450}",
            CreatedAt = DateTime.UtcNow,
        };

        _db.AdminPreferences.Add(pref);
        await _db.SaveChangesAsync(ct);
        return pref;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AdminCredential>> GetCredentialsAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var list = await _db.AdminCredentials
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.AdminId == adminId && !c.IsDeleted)
            .OrderByDescending(c => c.IssuedAtUtc)
            .ToListAsync(ct);

        if (list.Count > 0)
        {
            return list;
        }

        var defaults = new List<AdminCredential>
        {
            new()
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                TenantId = tenantId,
                Category = "CoachingLicense",
                IssuingBody = "UEFA",
                CredentialTitle = "UEFA Pro Coaching License",
                CertificateNumber = "UEFA-PRO-2024-8841",
                IssuedAtUtc = DateTime.UtcNow.AddMonths(-14),
                ExpiresAtUtc = DateTime.UtcNow.AddMonths(22),
                VerificationStatus = "Verified",
                StadiumZonesJson = "[\"Pitch-Side\",\"Technical Area\",\"Tactical Box\",\"Medical Room\",\"VIP Lounge\"]",
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                TenantId = tenantId,
                Category = "CoachingLicense",
                IssuingBody = "CAF",
                CredentialTitle = "CAF A Elite Tactical Diploma",
                CertificateNumber = "CAF-A-EGY-4092",
                IssuedAtUtc = DateTime.UtcNow.AddMonths(-20),
                ExpiresAtUtc = DateTime.UtcNow.AddDays(45),
                VerificationStatus = "Expiring",
                StadiumZonesJson = "[\"Pitch-Side\",\"Technical Area\"]",
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                TenantId = tenantId,
                Category = "SafeSport",
                IssuingBody = "FIFA / SafeSport",
                CredentialTitle = "FIFA Child-Safeguarding & DBS Enhanced Clearance",
                CertificateNumber = "DBS-SAFE-992014",
                IssuedAtUtc = DateTime.UtcNow.AddMonths(-6),
                ExpiresAtUtc = DateTime.UtcNow.AddMonths(18),
                VerificationStatus = "Verified",
                StadiumZonesJson = "[\"Academy Pitch\",\"Youth Dressing Rooms\",\"Medical Room\"]",
                CreatedAt = DateTime.UtcNow,
            },
        };

        _db.AdminCredentials.AddRange(defaults);
        await _db.SaveChangesAsync(ct);
        return defaults;
    }

    /// <inheritdoc />
    public async Task<AdminCredential> AddCredentialAsync(AdminCredential credential, CancellationToken ct = default)
    {
        _db.AdminCredentials.Add(credential);
        await _db.SaveChangesAsync(ct);
        return credential;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteCredentialAsync(Guid adminId, Guid credentialId, CancellationToken ct = default)
    {
        var item = await _db.AdminCredentials
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.Id == credentialId && c.AdminId == adminId && !c.IsDeleted, ct);
        if (item is null) return false;
        item.IsDeleted = true;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AdminDevice>> GetDevicesAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var list = await _db.AdminDevices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.AdminId == adminId && !d.IsDeleted)
            .OrderByDescending(d => d.PostureScore)
            .ToListAsync(ct);

        if (list.Count > 0)
        {
            return list;
        }

        var defaults = new List<AdminDevice>
        {
            new()
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                TenantId = tenantId,
                DeviceName = "Pitch-Side iPad Pro 13\" M4 (Technical Area #1)",
                DeviceCategory = "PitchTablet",
                PlatformOs = "iPadOS 18.3 Sovereign MDM",
                HardwareFingerprint = "A9F4-8821-M4PRO-CAIRO-01",
                PostureScore = 98,
                IsTrusted = true,
                LastOfflineSyncAtUtc = DateTime.UtcNow.AddMinutes(-18),
                OfflinePackagesJson = "[\"SquadRosters\",\"MedicalCards\",\"TacticalBoards\",\"SetPiecePlaybook\"]",
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                TenantId = tenantId,
                DeviceName = "Catapult Vector S7 Ultra-Wideband Stadium Receiver",
                DeviceCategory = "WearableBridge",
                PlatformOs = "Catapult Telemetry OS 6.4",
                HardwareFingerprint = "CAT-VEC-S7-STADIUM-NORTH",
                PostureScore = 95,
                IsTrusted = true,
                LastOfflineSyncAtUtc = DateTime.UtcNow.AddMinutes(-4),
                OfflinePackagesJson = "[\"LiveGpsBiometrics\",\"HeartRateVariability\",\"SprintThresholds\"]",
                CreatedAt = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                TenantId = tenantId,
                DeviceName = "STATSports Apex Pro Pod Dock — Academy Pitch 3",
                DeviceCategory = "WearableBridge",
                PlatformOs = "Apex Beacon Firmware 4.9",
                HardwareFingerprint = "STAT-APEX-DOCK-ACAD-03",
                PostureScore = 92,
                IsTrusted = true,
                LastOfflineSyncAtUtc = DateTime.UtcNow.AddHours(-2),
                OfflinePackagesJson = "[\"U19Biometrics\",\"LoadManagement\"]",
                CreatedAt = DateTime.UtcNow,
            },
        };

        _db.AdminDevices.AddRange(defaults);
        await _db.SaveChangesAsync(ct);
        return defaults;
    }

    /// <inheritdoc />
    public async Task<AdminDevice> AddDeviceAsync(AdminDevice device, CancellationToken ct = default)
    {
        _db.AdminDevices.Add(device);
        await _db.SaveChangesAsync(ct);
        return device;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteOrSyncDeviceAsync(Guid adminId, Guid deviceId, bool syncOnly, CancellationToken ct = default)
    {
        var item = await _db.AdminDevices
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.Id == deviceId && d.AdminId == adminId && !d.IsDeleted, ct);
        if (item is null) return false;

        if (syncOnly)
        {
            item.LastOfflineSyncAtUtc = DateTime.UtcNow;
            item.PostureScore = Math.Min(100, item.PostureScore + 1);
        }
        else
        {
            item.IsDeleted = true;
        }

        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AdminDelegation>> GetDelegationsAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await _db.AdminDelegations
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => (d.PrincipalAdminId == adminId || d.DelegateAdminId == adminId) && !d.IsDeleted)
            .OrderByDescending(d => d.StartsAtUtc)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<AdminDelegation> AddDelegationAsync(AdminDelegation delegation, CancellationToken ct = default)
    {
        _db.AdminDelegations.Add(delegation);
        await _db.SaveChangesAsync(ct);
        return delegation;
    }

    /// <inheritdoc />
    public async Task<bool> RevokeDelegationAsync(Guid adminId, Guid delegationId, CancellationToken ct = default)
    {
        var item = await _db.AdminDelegations
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.Id == delegationId && d.PrincipalAdminId == adminId && !d.IsDeleted, ct);
        if (item is null) return false;
        item.RevokedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PersonalAccessToken>> GetPersonalAccessTokensAsync(Guid adminId, CancellationToken ct = default)
    {
        return await _db.PersonalAccessTokens
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.AdminId == adminId && !p.IsDeleted && p.RevokedAtUtc == null)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<PersonalAccessToken> AddPersonalAccessTokenAsync(PersonalAccessToken pat, CancellationToken ct = default)
    {
        _db.PersonalAccessTokens.Add(pat);
        await _db.SaveChangesAsync(ct);
        return pat;
    }

    /// <inheritdoc />
    public async Task<bool> RevokePersonalAccessTokenAsync(Guid adminId, Guid tokenId, CancellationToken ct = default)
    {
        var item = await _db.PersonalAccessTokens
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == tokenId && p.AdminId == adminId && !p.IsDeleted, ct);
        if (item is null) return false;
        item.RevokedAtUtc = DateTime.UtcNow;
        item.RevokedReason = "Revoked via Sovereign Account Integrations";
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AdminSshKey>> GetSshKeysAsync(Guid adminId, CancellationToken ct = default)
    {
        return await _db.AdminSshKeys
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(k => k.AdminId == adminId && !k.IsDeleted)
            .OrderByDescending(k => k.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<AdminSshKey> AddSshKeyAsync(AdminSshKey sshKey, CancellationToken ct = default)
    {
        _db.AdminSshKeys.Add(sshKey);
        await _db.SaveChangesAsync(ct);
        return sshKey;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteSshKeyAsync(Guid adminId, Guid sshKeyId, CancellationToken ct = default)
    {
        var item = await _db.AdminSshKeys
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(k => k.Id == sshKeyId && k.AdminId == adminId && !k.IsDeleted, ct);
        if (item is null) return false;
        item.IsDeleted = true;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AdminWebhook>> GetWebhooksAsync(Guid adminId, CancellationToken ct = default)
    {
        return await _db.AdminWebhooks
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(w => w.AdminId == adminId && !w.IsDeleted)
            .OrderByDescending(w => w.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<AdminWebhook> AddWebhookAsync(AdminWebhook webhook, CancellationToken ct = default)
    {
        _db.AdminWebhooks.Add(webhook);
        await _db.SaveChangesAsync(ct);
        return webhook;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteWebhookAsync(Guid adminId, Guid webhookId, CancellationToken ct = default)
    {
        var item = await _db.AdminWebhooks
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(w => w.Id == webhookId && w.AdminId == adminId && !w.IsDeleted, ct);
        if (item is null) return false;
        item.IsDeleted = true;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    private static string GenerateDeterministicPin(Guid adminId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{adminId}:{DateTime.UtcNow:yyyyMMddHH}"));
        var val = (BitConverter.ToUInt32(hash, 0) % 900000) + 100000;
        return val.ToString("D6");
    }
}
