using System.Net;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cached runtime evaluator for <see cref="Identity.Domain.Entities.AdminSecurityProfile.AllowedCidrsJson"/>.
/// Used globally across all backend modules by <c>TrustedCidrEnforcementMiddleware</c>.
/// </summary>
public sealed class AdminCidrAllowlistService : IAdminCidrAllowlistEvaluator
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);
    private readonly IdentityDbContext _db;
    private readonly IMemoryCache _cache;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>Initializes a new instance of <see cref="AdminCidrAllowlistService"/>.</summary>
    public AdminCidrAllowlistService(
        IdentityDbContext db,
        IMemoryCache cache,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _db = db;
        _cache = cache;
        _rlsElevation = rlsElevation;
    }

    private static string CacheKey(Guid adminId) => $"admin:{adminId}:trusted_cidrs";

    /// <inheritdoc />
    public async Task<(bool Allowed, string? Reason)> EvaluateAsync(
        Guid adminId,
        string? clientIpAddress,
        CancellationToken ct = default
    )
    {
        if (!CidrAllowlistMatcher.TryParseClientIp(clientIpAddress, out var clientIp))
            return (true, null);

        if (IPAddress.IsLoopback(clientIp))
            return (true, null);

        var cidrs = await GetCachedCidrsAsync(adminId, ct);
        if (CidrAllowlistMatcher.IsUnrestricted(cidrs))
            return (true, null);

        if (CidrAllowlistMatcher.MatchesAny(clientIp, cidrs))
            return (true, null);

        return (
            false,
            $"Client IP '{clientIpAddress}' is not within the configured CIDR allowlist."
        );
    }

    /// <inheritdoc />
    public void Invalidate(Guid adminId) => _cache.Remove(CacheKey(adminId));

    private async Task<IReadOnlyList<string>> GetCachedCidrsAsync(
        Guid adminId,
        CancellationToken ct
    )
    {
        var key = CacheKey(adminId);
        if (_cache.TryGetValue(key, out IReadOnlyList<string>? cached) && cached is not null)
            return cached;

        // TrustedCidrEnforcementMiddleware runs during request security validation (including
        // switched X-Tenant-Context drill-downs). Without IdentityResolution elevation, RLS could
        // hide the admin's security profile and return null, which IsUnrestricted() would cache as
        // unrestricted for 5 minutes (fail-open).
        using var rlsScope =
            _rlsElevation?.Begin(
                RlsElevationReason.IdentityResolution,
                "AdminCidrAllowlistService.GetCachedCidrs"
            )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.IdentityResolution,
                "AdminCidrAllowlistService.GetCachedCidrs"
            );

        var rawJson = await _db
            .AdminSecurityProfiles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.AdminId == adminId && !p.IsDeleted)
            .Select(p => p.AllowedCidrsJson)
            .FirstOrDefaultAsync(ct);

        var parsed = CidrAllowlistMatcher.ParseJson(rawJson);
        _cache.Set(key, parsed, CacheTtl);
        return parsed;
    }
}
