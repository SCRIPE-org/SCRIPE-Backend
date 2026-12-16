using Core.Application.Caching;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Generation-fenced eviction and lookup cache helpers for <see cref="VerifiedOriginEvaluator"/>.
/// </summary>
public sealed partial class VerifiedOriginEvaluator
{
    private const string GenerationCacheKey = "verified-origin:gen";
    private const string EntryPrefix = "verified-origin:host:";
    internal const string AuthOriginEntryPrefix = "auth-origin:domain:";
    private static readonly TimeSpan DefaultCacheTtl = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan GenerationKeyTtl = TimeSpan.FromDays(1);

    /// <inheritdoc />
    public async Task EvictDomainAsync(string? domain, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(domain))
            return;

        var normalizedHost = ExtractBareHost(domain);
        if (string.IsNullOrEmpty(normalizedHost))
            return;

        await EvictNormalizedHostAsync(await GetGenerationAsync(ct), normalizedHost, ct);
    }

    /// <inheritdoc />
    public async Task EvictTenantDomainsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
            return;

        var domains = await _domainRepository.GetByTenantIdAsync(tenantId, ct);
        var generation = await GetGenerationAsync(ct);

        foreach (var domain in domains)
        {
            var normalized = ExtractBareHost(domain.Domain);
            if (!string.IsNullOrEmpty(normalized))
            {
                await EvictNormalizedHostAsync(generation, normalized, ct);
            }
        }
    }

    /// <inheritdoc />
    public async Task EvictAllAsync(CancellationToken ct = default)
    {
        var nextGeneration = Guid.NewGuid().ToString("N");
        await _cache.SetAsync(GenerationCacheKey, nextGeneration, GenerationKeyTtl, ct);
    }

    private async Task EvictNormalizedHostAsync(
        string generation,
        string normalizedHost,
        CancellationToken ct
    )
    {
        var hostGenKey = BuildHostGenerationKey(normalizedHost);
        var hostGeneration = await CacheGenerationFence.ReadGenerationAsync(_cache, hostGenKey, ct);
        await CacheGenerationFence.BumpGenerationAsync(_cache, hostGenKey, GenerationKeyTtl, ct);
        await _cache.RemoveAsync(BuildEntryKey(generation, hostGeneration, normalizedHost), ct);
        await _cache.RemoveAsync(
            BuildAuthOriginEntryKey(generation, hostGeneration, normalizedHost),
            ct
        );
    }

    private async Task<string> GetGenerationAsync(CancellationToken ct)
    {
        var generation = await _cache.GetAsync<string>(GenerationCacheKey, ct);
        return string.IsNullOrWhiteSpace(generation) ? "v0" : generation;
    }

    internal static string BuildHostGenerationKey(string host) =>
        $"verified-origin:host-gen:{host}";

    internal static string BuildAuthOriginEntryKey(
        string generation,
        long hostGeneration,
        string host
    ) => $"{AuthOriginEntryPrefix}{generation}:hg={hostGeneration}:{host}";

    private static string BuildEntryKey(string generation, long hostGeneration, string host) =>
        $"{EntryPrefix}{generation}:hg={hostGeneration}:{host}";

    private static string ExtractBareHost(string value)
    {
        var trimmed = value.Trim();
        if (
            Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)
        )
            return uri.Host.Trim().TrimEnd('.').ToLowerInvariant();

        return trimmed.TrimEnd('/').TrimEnd('.').ToLowerInvariant();
    }
}
