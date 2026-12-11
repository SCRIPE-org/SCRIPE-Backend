using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Application.Behaviors;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Validates bearer Personal Access Tokens (<c>scr_pat_...</c>) against
/// <see cref="IdentityDbContext.PersonalAccessTokens"/> (bypassing ambient tenant filters),
/// enforces revocation/expiry/IP-CIDR/owner-lockout/tenant-status, stamps <c>LastUsedAtUtc</c>,
/// and intersects the owner's live permissions with the token's <c>ScopesJson</c>.
/// </summary>
public sealed class PersonalAccessTokenAuthenticator : IPersonalAccessTokenAuthenticator
{
    private readonly IdentityDbContext _db;
    private readonly IAdminPermissionCache _permissionCache;

    /// <summary>Initializes a new instance of <see cref="PersonalAccessTokenAuthenticator"/>.</summary>
    public PersonalAccessTokenAuthenticator(
        IdentityDbContext db,
        IAdminPermissionCache permissionCache
    )
    {
        _db = db;
        _permissionCache = permissionCache;
    }

    /// <inheritdoc />
    public async Task<PersonalAccessTokenValidationResult> AuthenticateAsync(
        string rawToken,
        string? clientIpAddress,
        CancellationToken ct = default
    )
    {
        if (
            string.IsNullOrWhiteSpace(rawToken)
            || !rawToken.StartsWith("scr_pat_", StringComparison.Ordinal)
        )
            return PersonalAccessTokenValidationResult.Fail(
                "Invalid personal access token format."
            );

        var tokenHash = SovereignAccountSecurityEvaluator.HashSha256(rawToken);
        var now = DateTime.UtcNow;

        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "PersonalAccessTokenAuthenticator.Authenticate"
        );
        var pat = await _db
            .PersonalAccessTokens.IgnoreQueryFilters()
            .AsNoTracking()
            .Include(p => p.Admin)
                .ThenInclude(a => a!.Tenant)
            .FirstOrDefaultAsync(p => p.TokenHash == tokenHash && !p.IsDeleted, ct);

        if (pat is null || pat.IsRevoked || pat.ExpiresAtUtc <= now)
            return PersonalAccessTokenValidationResult.Fail(
                "Personal access token is invalid, revoked, or expired."
            );

        if (pat.Admin is null || pat.Admin.IsDeleted || !pat.Admin.IsActive)
            return PersonalAccessTokenValidationResult.Fail("Token owner account is inactive.");

        if (pat.Admin.LockoutEnd.HasValue && pat.Admin.LockoutEnd.Value > now)
            return PersonalAccessTokenValidationResult.Fail("Token owner account is locked out.");

        var effectiveTenantId = pat.TenantId ?? pat.Admin.TenantId;
        if (effectiveTenantId.HasValue)
        {
            var tenant = pat.Admin.Tenant
                ?? await _db
                    .Tenants.IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t => t.Id == effectiveTenantId.Value, ct);

            if (tenant is null || tenant.IsDeleted || !tenant.IsActive || tenant.IsSuspended)
                return PersonalAccessTokenValidationResult.Fail(
                    "Token tenant is inactive or suspended."
                );
        }

        // Strict CIDR enforcement for PATs (no loopback bypass when explicit CIDRs are pinned).
        var patCidrs = CidrAllowlistMatcher.ParseJson(pat.AllowedCidrsJson);
        if (!CidrAllowlistMatcher.IsUnrestricted(patCidrs))
        {
            if (
                !CidrAllowlistMatcher.TryParseClientIp(clientIpAddress, out var parsedIp)
                || !CidrAllowlistMatcher.MatchesAny(parsedIp, patCidrs)
            )
            {
                return PersonalAccessTokenValidationResult.Fail(
                    "Client IP address is not permitted by this personal access token's CIDR policy."
                );
            }
        }

        var tokenScopes = CidrAllowlistMatcher
            .ParseJson(pat.ScopesJson)
            .Where(static s =>
                !string.IsNullOrWhiteSpace(s)
                && s != "*"
                && !s.EndsWith(".*", StringComparison.Ordinal)
            )
            .Select(static s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var ownerPermissions = await _permissionCache.GetPermissionsAsync(pat.AdminId, ct);
        var isProtected = await _permissionCache.GetIsSystemProtectedAdminAsync(pat.AdminId, ct);

        IEnumerable<string> intersected =
            isProtected && ownerPermissions.Count == 0
                ? tokenScopes
                : tokenScopes.Where(s => ownerPermissions.Contains(s));

        if (effectiveTenantId.HasValue)
        {
            var platformOnlyCodes = await _permissionCache.GetPlatformOnlyPermissionCodesAsync(ct);
            intersected = intersected.Where(s => !platformOnlyCodes.Contains(s));
        }

        var effectivePermissions = intersected.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var truncatedIp = clientIpAddress is { Length: > 50 }
            ? clientIpAddress[..50]
            : clientIpAddress;

        await StampUsageAsync(pat.Id, now, truncatedIp, ct);

        return new PersonalAccessTokenValidationResult(
            IsValid: true,
            AdminId: pat.AdminId,
            PatId: pat.Id,
            Username: pat.Admin.Username,
            TenantId: effectiveTenantId,
            HierarchyPath: pat.Admin.Tenant?.HierarchyPath,
            EffectivePermissions: effectivePermissions
        );
    }

    /// <inheritdoc />
    public async Task<bool> IsTokenActiveAsync(Guid patId, CancellationToken ct = default)
    {
        if (patId == Guid.Empty)
            return false;

        var now = DateTime.UtcNow;
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "PersonalAccessTokenAuthenticator.IsTokenActive"
        );

        return await _db
            .PersonalAccessTokens.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                p =>
                    p.Id == patId
                    && !p.IsDeleted
                    && p.RevokedAtUtc == null
                    && p.ExpiresAtUtc > now
                    && p.Admin != null
                    && !p.Admin.IsDeleted
                    && p.Admin.IsActive
                    && (!p.Admin.LockoutEnd.HasValue || p.Admin.LockoutEnd.Value <= now),
                ct
            );
    }

    private async Task StampUsageAsync(
        Guid patId,
        DateTime utcNow,
        string? ip,
        CancellationToken ct
    )
    {
        try
        {
            using var _ = RlsElevationScope.BeginAmbient(
                RlsElevationReason.PreAuthLookup,
                "PersonalAccessTokenAuthenticator.StampUsage"
            );
            if (_db.Database.IsRelational())
            {
                await _db
                    .PersonalAccessTokens.IgnoreQueryFilters()
                    .Where(p => p.Id == patId && !p.IsDeleted)
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(p => p.LastUsedAtUtc, utcNow)
                                .SetProperty(p => p.LastUsedIp, ip),
                        ct
                    );
                return;
            }

            var tracked = await _db
                .PersonalAccessTokens.IgnoreQueryFilters()
                .FirstOrDefaultAsync(p => p.Id == patId && !p.IsDeleted, ct);
            if (tracked is not null)
            {
                tracked.LastUsedAtUtc = utcNow;
                tracked.LastUsedIp = ip;
                await _db.SaveChangesAsync(ct);
            }
        }
        catch
        {
            // Usage telemetry must never fail an authenticated API call.
        }
    }
}
