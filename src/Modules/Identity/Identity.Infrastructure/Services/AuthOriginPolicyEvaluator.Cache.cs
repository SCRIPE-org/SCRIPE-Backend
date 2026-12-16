using Core.Application.Caching;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Bounded-TTL domain-lookup caching aligned with <see cref="VerifiedOriginEvaluator"/>
/// so repeated browser refresh origin validation avoids redundant <c>TenantDomains</c> SQL hits.
/// </summary>
public sealed partial class AuthOriginPolicyEvaluator
{
    private const string GenerationCacheKey = "verified-origin:gen";
    private static readonly TimeSpan OriginCacheTtl = TimeSpan.FromSeconds(60);

    internal sealed record CachedDomainPolicySnapshot(
        bool Found,
        Guid TenantId,
        bool IsVerified,
        bool IsActive,
        bool IsDeleted,
        bool TenantFound,
        bool TenantIsActive,
        bool TenantIsDeleted,
        bool TenantIsSuspended
    )
    {
        public static readonly CachedDomainPolicySnapshot NotFound = new(
            Found: false,
            TenantId: Guid.Empty,
            IsVerified: false,
            IsActive: false,
            IsDeleted: false,
            TenantFound: false,
            TenantIsActive: false,
            TenantIsDeleted: false,
            TenantIsSuspended: false
        );

        public static CachedDomainPolicySnapshot FromEntity(TenantDomain? domain) =>
            domain is null
                ? NotFound
                : new(
                    Found: true,
                    TenantId: domain.TenantId,
                    IsVerified: domain.IsVerified,
                    IsActive: domain.IsActive,
                    IsDeleted: domain.IsDeleted,
                    TenantFound: domain.Tenant is not null,
                    TenantIsActive: domain.Tenant?.IsActive ?? false,
                    TenantIsDeleted: domain.Tenant?.IsDeleted ?? false,
                    TenantIsSuspended: domain.Tenant?.IsSuspended ?? false
                );
    }

    private async Task<CachedDomainPolicySnapshot> ResolveDomainPolicySnapshotAsync(
        string normalizedHost,
        CancellationToken ct
    )
    {
        if (_cache is null)
        {
            var direct = await _tenantDomainRepository.GetActiveVerifiedByDomainAsync(
                normalizedHost,
                ct
            );
            return CachedDomainPolicySnapshot.FromEntity(direct);
        }

        var generation = await _cache.GetAsync<string>(GenerationCacheKey, ct);
        var effectiveGen = string.IsNullOrWhiteSpace(generation) ? "v0" : generation;
        var hostGenKey = VerifiedOriginEvaluator.BuildHostGenerationKey(normalizedHost);
        var hostGeneration = await CacheGenerationFence.ReadGenerationAsync(_cache, hostGenKey, ct);
        var cacheKey = VerifiedOriginEvaluator.BuildAuthOriginEntryKey(
            effectiveGen,
            hostGeneration,
            normalizedHost
        );

        var cached = await _cache.GetAsync<CachedDomainPolicySnapshot>(cacheKey, ct);
        if (cached is not null)
        {
            return cached;
        }

        var record = await _tenantDomainRepository.GetActiveVerifiedByDomainAsync(
            normalizedHost,
            ct
        );
        var snapshot = CachedDomainPolicySnapshot.FromEntity(record);

        var postReadGen = await _cache.GetAsync<string>(GenerationCacheKey, ct);
        var postReadEffectiveGen = string.IsNullOrWhiteSpace(postReadGen) ? "v0" : postReadGen;
        var postReadHostGeneration = await CacheGenerationFence.ReadGenerationAsync(
            _cache,
            hostGenKey,
            ct
        );
        if (
            string.Equals(postReadEffectiveGen, effectiveGen, StringComparison.Ordinal)
            && postReadHostGeneration == hostGeneration
        )
        {
            await _cache.SetAsync(cacheKey, snapshot, OriginCacheTtl, ct);
        }

        return snapshot;
    }
}
