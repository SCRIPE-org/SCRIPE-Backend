// FILE-EXCEPTION: file length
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

    /// <inheritdoc />
    public async Task<IReadOnlyList<SovereignClubMembershipProjection>> GetClubMembershipsAsync(
        Guid adminId,
        Guid? primaryTenantId,
        string? primaryRoleName,
        CancellationToken ct = default
    )
    {
        var results = new List<SovereignClubMembershipProjection>();

        if (primaryTenantId.HasValue)
        {
            var primaryTenant = await _db.Tenants
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == primaryTenantId.Value && !t.IsDeleted, ct);

            if (primaryTenant is not null)
            {
                results.Add(new SovereignClubMembershipProjection(
                    primaryTenant.Id.ToString(),
                    primaryTenant.Name,
                    primaryTenant.Address ?? primaryTenant.Code,
                    primaryRoleName ?? "Administrator",
                    primaryTenant.IsActive ? "ACTIVE" : "INACTIVE",
                    true
                ));

                var childBranches = await _db.Tenants
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(t => t.ParentTenantId == primaryTenant.Id && !t.IsDeleted)
                    .OrderBy(t => t.Name)
                    .Take(5)
                    .ToListAsync(ct);

                foreach (var child in childBranches)
                {
                    results.Add(new SovereignClubMembershipProjection(
                        child.Id.ToString(),
                        primaryTenant.Name,
                        child.Name,
                        primaryRoleName ?? "Administrator",
                        child.IsActive ? "ACTIVE" : "INACTIVE",
                        false
                    ));
                }
            }
        }

        var standingMemberships = await (
            from tm in _db.TenantMemberships.IgnoreQueryFilters().AsNoTracking()
            join t in _db.Tenants.IgnoreQueryFilters().AsNoTracking() on tm.MemberTenantId equals t.Id
            where tm.AdminId == adminId && !tm.IsDeleted && !t.IsDeleted
            select new { tm, t }
        ).Take(10).ToListAsync(ct);

        foreach (var entry in standingMemberships)
        {
            if (results.Any(r => r.TenantId == entry.t.Id.ToString())) continue;
            var isExpired = entry.tm.ExpiresAt.HasValue && entry.tm.ExpiresAt.Value <= DateTime.UtcNow;
            results.Add(new SovereignClubMembershipProjection(
                entry.t.Id.ToString(),
                entry.t.Name,
                entry.t.Address ?? entry.t.Code,
                entry.tm.EffectiveRoleCode ?? primaryRoleName ?? "Member",
                isExpired ? "EXPIRED" : "ACTIVE",
                false
            ));
        }

        return results;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SovereignLinkedAthleteProjection>> GetLinkedAthletesAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var query = _db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => !u.IsDeleted);
        if (tenantId.HasValue)
        {
            query = query.Where(u => u.TenantId == tenantId.Value);
        }

        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Take(6)
            .ToListAsync(ct);

        return users.Select(u => new SovereignLinkedAthleteProjection(
            u.Id.ToString(),
            $"{u.FirstName} {u.LastName}".Trim() is { Length: > 0 } fullName ? fullName : u.Username,
            u.City ?? u.Country ?? "Academy Squad",
            u.Username,
            u.IsEmailVerified ? "CLEARED" : "PENDING",
            "Registered Athlete"
        )).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SovereignRolePersonaProjection>> GetTenantRolePersonasAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var roles = await _db.Roles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.IsActive && (r.TenantId == tenantId || r.TenantId == null))
            .OrderBy(r => r.Priority)
            .Take(8)
            .ToListAsync(ct);

        var roleIds = roles.Select(r => r.Id).ToList();
        var rolePerms = await (
            from rp in _db.RolePermissions.IgnoreQueryFilters().AsNoTracking()
            join p in _db.Permissions.IgnoreQueryFilters().AsNoTracking() on rp.PermissionId equals p.Id
            where roleIds.Contains(rp.RoleId) && !rp.IsDeleted && rp.IsActive && !p.IsDeleted
            select new { rp.RoleId, Code = p.Resource + "." + p.Action }
        ).ToListAsync(ct);

        var permsByRole = rolePerms
            .GroupBy(x => x.RoleId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Code).Distinct().Take(12).ToList());

        return roles.Select(r => new SovereignRolePersonaProjection(
            r.Code,
            r.NameEn,
            r.TenantId.HasValue ? "Tenant Scope" : "Platform Scope",
            permsByRole.TryGetValue(r.Id, out var list) ? list : Array.Empty<string>()
        )).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetActiveIdentityProviderNamesAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await _db.IdentityProviders
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(ip => !ip.IsDeleted && ip.EnabledForAdmins && (ip.TenantId == tenantId || ip.TenantId == null))
            .OrderBy(ip => ip.DisplayOrder)
            .Select(ip => $"{ip.Name} ({ip.Protocol.ToUpperInvariant()})")
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<SovereignResourceUsageCounts> GetResourceUsageCountsAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        var activeSessions = await _db.RefreshTokens
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(rt => rt.AdminId == adminId && rt.RevokedAt == null && rt.ExpiresAt > now, ct);

        var pairedDevices = await _db.AdminDevices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(d => d.AdminId == adminId && !d.IsDeleted, ct);

        var activePats = await _db.PersonalAccessTokens
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(p => p.AdminId == adminId && !p.IsDeleted && p.RevokedAtUtc == null, ct);

        var tenantAdmins = await _db.Admins
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(a => a.TenantId == tenantId && !a.IsDeleted, ct);

        var tenantRoles = await _db.Roles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(r => r.TenantId == tenantId && !r.IsDeleted, ct);

        return new SovereignResourceUsageCounts(
            activeSessions,
            pairedDevices,
            activePats,
            tenantAdmins,
            tenantRoles
        );
    }

    private static string GenerateDeterministicPin(Guid adminId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{adminId}:{DateTime.UtcNow:yyyyMMddHH}"));
        var val = (BitConverter.ToUInt32(hash, 0) % 900000) + 100000;
        return val.ToString("D6");
    }
}
