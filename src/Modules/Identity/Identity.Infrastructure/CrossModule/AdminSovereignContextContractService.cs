using Core.Application.Abstractions;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.CrossModule;

/// <summary>
/// Default implementation of <see cref="IAdminSovereignContextContract"/> backed by <see cref="IdentityDbContext"/>.
/// Uses <c>AsNoTracking()</c> for zero-allocation read queries.
/// </summary>
public sealed class AdminSovereignContextContractService : IAdminSovereignContextContract
{
    private readonly IdentityDbContext _dbContext;

    public AdminSovereignContextContractService(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<bool> HasValidCredentialAsync(
        Guid adminId,
        string credentialType,
        CancellationToken ct = default
    )
    {
        var nowUtc = DateTime.UtcNow;
        return await _dbContext.AdminCredentials
            .AsNoTracking()
            .AnyAsync(
                c => c.AdminId == adminId
                    && !c.IsDeleted
                    && (c.Category == credentialType || c.CredentialTitle == credentialType)
                    && c.VerificationStatus == "Verified"
                    && (c.ExpiresAtUtc == null || c.ExpiresAtUtc > nowUtc),
                ct
            );
    }

    /// <inheritdoc />
    public async Task<AdminTelemetryPreferencesDto> GetPreferencesAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var pref = await _dbContext.AdminPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.AdminId == adminId && !p.IsDeleted, ct);

        if (pref is null)
        {
            return new AdminTelemetryPreferencesDto(
                adminId,
                "UTC",
                "km/h",
                "m",
                "kg",
                "C",
                "TacticalAnalyst",
                "4-3-3",
                false
            );
        }

        var isImperial = string.Equals(pref.TelemetryUnitSystem, "imperial", StringComparison.OrdinalIgnoreCase);

        return new AdminTelemetryPreferencesDto(
            adminId,
            pref.OperatingTimezone,
            isImperial ? "mph" : "km/h",
            isImperial ? "yd" : "m",
            isImperial ? "lbs" : "kg",
            isImperial ? "F" : "C",
            pref.AiCopilotPersonaJson,
            pref.TacticalIdentityJson,
            pref.PrivacyBlurEnabled
        );
    }

    /// <inheritdoc />
    public async Task<AdminActiveDelegationDto?> GetActiveDelegationAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var nowUtc = DateTime.UtcNow;
        var delegation = await _dbContext.AdminDelegations
            .AsNoTracking()
            .Where(
                d => d.DelegateAdminId == adminId
                    && !d.IsDeleted
                    && d.RevokedAtUtc == null
                    && d.StartsAtUtc <= nowUtc
                    && d.ExpiresAtUtc > nowUtc
            )
            .OrderByDescending(d => d.StartsAtUtc)
            .FirstOrDefaultAsync(ct);

        if (delegation is null)
        {
            return null;
        }

        return new AdminActiveDelegationDto(
            delegation.Id,
            delegation.PrincipalAdminId,
            delegation.DelegateAdminId,
            delegation.GrantedScopesJson,
            delegation.StartsAtUtc,
            delegation.ExpiresAtUtc
        );
    }
}
