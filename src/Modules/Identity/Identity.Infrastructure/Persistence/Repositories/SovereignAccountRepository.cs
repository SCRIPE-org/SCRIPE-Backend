using System.Security.Cryptography;
using System.Text;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="ISovereignAccountRepository"/>.
/// Enforces strict admin-ownership filtering and queries real database entities via AsNoTracking().
/// </summary>
public sealed partial class SovereignAccountRepository : ISovereignAccountRepository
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
            AllowedCidrsJson = "[]",
            SigningKeyPublicPem = $"-----BEGIN PUBLIC KEY-----\n{Convert.ToBase64String(SHA256.HashData(adminId.ToByteArray()))}\n-----END PUBLIC KEY-----",
            DigitalSealSvg = $"SCRIPE-SEAL-{adminId.ToString("N")[..8].ToUpperInvariant()}",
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

        var tenant = tenantId.HasValue
            ? await _db.Tenants.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId.Value && !t.IsDeleted, ct)
            : null;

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
            OperatingTimezone = tenant?.TimeZone ?? "UTC",
            NumeralSystem = "latn",
            CalendarSystem = "gregory",
            FirstDayOfWeek = "Saturday",
            TelemetryUnitSystem = "metric",
            TacticalIdentityJson = "{\"formation\":\"4-3-3\",\"pressingHeight\":78,\"buildUpStyle\":\"Possession Press\",\"preferredFoot\":\"Right\",\"mentality\":\"High-Octane Vertical\"}",
            AiCopilotPersonaJson = "{\"persona\":\"TacticalAnalyst\",\"vocabulary\":\"UEFA-Pro\",\"briefingTimeUtc\":\"06:30\",\"briefingEnabled\":true,\"weights\":{\"xg\":90,\"ppda\":85,\"sprintLoad\":80,\"medicalRisk\":95}}",
            NotificationMatrixJson = "{\"kickoffFocusMode\":true,\"quietHoursStart\":\"23:00\",\"quietHoursEnd\":\"07:00\",\"vipOverrideMedical\":true,\"vipOverridePresident\":true,\"channels\":{\"security\":[\"email\",\"inApp\",\"push\"],\"tactical\":[\"inApp\",\"push\"],\"medical\":[\"email\",\"inApp\",\"whatsapp\",\"push\"],\"commercial\":[\"email\",\"inApp\"]}}",
            LaunchpadHotkeysJson = "{\"commandBar\":\"Mod+K\",\"privacyBlur\":\"Alt+P\",\"saveChanges\":\"Mod+S\",\"tacticalBoard\":\"G then T\",\"medicalRoom\":\"G then M\"}",
            SavedPresetsJson = "[]",
            ExpenseLedgerJson = "{\"corporateCardLast4\":\"8842\",\"monthlyLimitUsd\":15000,\"facilityCreditBalanceUsd\":2450,\"expenses\":[],\"invoices\":[]}",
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
        return await _db.AdminCredentials
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.AdminId == adminId && !c.IsDeleted)
            .OrderByDescending(c => c.IssuedAtUtc)
            .ToListAsync(ct);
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
        return await _db.AdminDevices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.AdminId == adminId && !d.IsDeleted)
            .OrderByDescending(d => d.PostureScore)
            .ToListAsync(ct);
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

    private static string GenerateDeterministicPin(Guid adminId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{adminId}:{DateTime.UtcNow:yyyyMMddHH}"));
        var val = (BitConverter.ToUInt32(hash, 0) % 900000) + 100000;
        return val.ToString("D6");
    }
}
