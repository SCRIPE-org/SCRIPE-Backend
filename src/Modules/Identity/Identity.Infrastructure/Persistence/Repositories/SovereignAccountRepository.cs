using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="ISovereignAccountRepository"/>.
/// Operates against <see cref="IdentityDbContext"/> with explicit <c>AsNoTracking()</c> for read queries
/// and tenant-aware entity creation.
/// </summary>
public sealed partial class SovereignAccountRepository : ISovereignAccountRepository
{
    private readonly IdentityDbContext _db;

    /// <summary>
    /// Initializes a new instance of <see cref="SovereignAccountRepository"/>.
    /// </summary>
    public SovereignAccountRepository(IdentityDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<UserSecurityProfile> GetOrCreateSecurityProfileAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(GetOrCreateSecurityProfileAsync));
        var existing = await _db
            .UserSecurityProfiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.UserId == userId && !x.IsDeleted, ct);

        if (existing is not null)
        {
            if (!tenantId.HasValue)
            {
                if (existing.SupportVerificationPin == "842-910")
                {
                    existing.SupportVerificationPin = null;
                    existing.SupportPinExpiresAtUtc = null;
                }
                return existing;
            }

            if (
                string.IsNullOrWhiteSpace(existing.SupportVerificationPin)
                || existing.SupportVerificationPin == "842-910"
                || existing.SupportPinExpiresAtUtc is null
                || existing.SupportPinExpiresAtUtc <= DateTime.UtcNow
            )
            {
                existing.SupportVerificationPin = GenerateSupportPin();
                existing.SupportPinExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
            }
            return existing;
        }

        var created = new UserSecurityProfile
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            AllowedCidrsJson = "[\"0.0.0.0/0\"]",
            SupportVerificationPin = tenantId.HasValue ? GenerateSupportPin() : null,
            SupportPinExpiresAtUtc = tenantId.HasValue ? DateTime.UtcNow.AddMinutes(15) : null,
        };

        _db.UserSecurityProfiles.Add(created);
        return created;
    }

    /// <inheritdoc />
    public async Task<UserSecurityProfile?> GetSecurityProfileReadOnlyAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(GetSecurityProfileReadOnlyAsync));
        return await _db
            .UserSecurityProfiles.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.UserId == userId && !x.IsDeleted, ct);
    }

    /// <inheritdoc />
    public async Task<UserPreference> GetOrCreatePreferenceAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    ) => (await GetOrCreatePreferenceTrackedAsync(userId, tenantId, ct)).Preference;

    /// <inheritdoc />
    public async Task<(
        UserPreference Preference,
        bool AlreadyExisted
    )> GetOrCreatePreferenceTrackedAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(GetOrCreatePreferenceTrackedAsync));
        var existing = await _db
            .UserPreferences.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.UserId == userId && !x.IsDeleted, ct);

        if (existing is not null)
            return (existing, true);

        var created = new UserPreference
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            SchemaVersion = 5,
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
            NotificationMatrixJson =
                "{\"channels\":{\"Security\":[\"InApp\",\"Email\"],\"System\":[\"InApp\",\"Email\"],\"Activity\":[\"InApp\"],\"General\":[\"InApp\"]},\"quietHoursStart\":\"23:00\",\"quietHoursEnd\":\"07:00\",\"securityBypassQuietHours\":true}",
            LaunchpadHotkeysJson =
                "[{\"actionId\":\"cmd.palette\",\"label\":\"Global Command Palette\",\"combo\":\"Ctrl+K\"},{\"actionId\":\"privacy.blur\",\"label\":\"Broadcast Privacy Blur\",\"combo\":\"Alt+P\"},{\"actionId\":\"account.security\",\"label\":\"Security & Passkeys\",\"combo\":\"G then S\"},{\"actionId\":\"account.notifications\",\"label\":\"Notifications & Quiet Hours\",\"combo\":\"G then N\"}]",
            SavedPresetsJson =
                "[{\"id\":\"preset-exec\",\"name\":\"Executive B2B Overview\",\"module\":\"Identity\",\"isDefault\":true},{\"id\":\"preset-ops\",\"name\":\"Multi-Branch Operations\",\"module\":\"Venue\",\"isDefault\":false}]",
        };

        _db.UserPreferences.Add(created);
        return (created, false);
    }

    /// <inheritdoc />
    public async Task<UserPreference?> GetPreferenceReadOnlyAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(GetPreferenceReadOnlyAsync));
        return await _db
            .UserPreferences.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.UserId == userId && !x.IsDeleted, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserDelegation>> GetDelegationsAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(GetDelegationsAsync));
        return await _db
            .UserDelegations.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x =>
                (x.PrincipalUserId == userId || x.DelegateUserId == userId)
                && !x.IsDeleted
                && x.TenantId == tenantId
            )
            .OrderByDescending(x => x.StartsAtUtc)
            .Take(50)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public Task<UserDelegation> AddDelegationAsync(
        UserDelegation delegation,
        CancellationToken ct = default
    )
    {
        _db.UserDelegations.Add(delegation);
        return Task.FromResult(delegation);
    }

    /// <inheritdoc />
    public async Task<bool> RevokeDelegationAsync(
        Guid userId,
        Guid delegationId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(RevokeDelegationAsync));
        var item = await _db
            .UserDelegations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x => x.Id == delegationId && x.PrincipalUserId == userId && !x.IsDeleted,
                ct
            );
        if (item is null)
            return false;

        item.RevokedAtUtc = DateTime.UtcNow;
        return true;
    }

    /// <inheritdoc />
    public Task<int> CountActivePersonalAccessTokensAsync(
        Guid userId,
        Guid tenantId,
        DateTime nowUtc,
        CancellationToken ct = default
    ) =>
        _db.PersonalAccessTokens.AsNoTracking()
            .CountAsync(
                x => x.UserId == userId
                    && x.TenantId == tenantId
                    && !x.IsDeleted
                    && x.RevokedAtUtc == null
                    && x.ExpiresAtUtc > nowUtc,
                ct
            );

    /// <inheritdoc />
    public async Task<IReadOnlyList<PersonalAccessToken>> GetPersonalAccessTokensAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(GetPersonalAccessTokensAsync));
        return await _db
            .PersonalAccessTokens.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x => x.UserId == userId && !x.IsDeleted && x.RevokedAtUtc == null)
            .OrderByDescending(x => x.CreatedAt)
            .Take(50)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public Task<PersonalAccessToken> AddPersonalAccessTokenAsync(
        PersonalAccessToken pat,
        CancellationToken ct = default
    )
    {
        _db.PersonalAccessTokens.Add(pat);
        return Task.FromResult(pat);
    }

    /// <inheritdoc />
    public async Task<bool> RevokePersonalAccessTokenAsync(
        Guid userId,
        Guid patId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(RevokePersonalAccessTokenAsync));
        var item = await _db
            .PersonalAccessTokens.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == patId && x.UserId == userId && !x.IsDeleted, ct);
        if (item is null)
            return false;

        item.RevokedAtUtc = DateTime.UtcNow;
        item.RevokedReason = "Revoked via Enterprise Account Integrations";
        return true;
    }

    private static IDisposable BeginSovereignScope(string operation) =>
        RlsElevationScope.BeginAmbient(
            RlsElevationReason.SovereignSelfAccount,
            $"SovereignAccountRepository.{operation}"
        );
}
