using AstraFlow.Assertions;
using Core.Infrastructure.Services;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Identity.Application.Tests;

/// <summary>
/// Regression coverage for SF-6: a revoked device/session must reject the already-issued access
/// token on its next request, not just stop it from being refreshed later.
/// </summary>
public sealed class AccountRevocationCacheTests
{
    private readonly MemoryCache _sharedCache = new(new MemoryCacheOptions());

    private AccountRevocationCache NewCache() =>
        new(new MemoryCacheService(_sharedCache, NullLogger<MemoryCacheService>.Instance));

    private readonly Guid _accountId = Guid.NewGuid();

    /// <summary>
    /// Verifies tokens for accounts never marked as revoked are allowed.
    /// </summary>
    [Fact]
    public async Task IsTokenRevoked_ShouldReturnFalse_WhenAccountWasNeverMarked()
    {
        (await NewCache().IsTokenRevokedAsync(_accountId, DateTime.UtcNow)).Should().BeFalse();
    }

    /// <summary>
    /// Verifies revocation written through one cache adapter instance rejects earlier tokens across instances.
    /// </summary>
    [Fact]
    public async Task IsTokenRevoked_ShouldBeVisibleAcrossCacheAdapters_ForATokenIssuedBeforeTheRevocation()
    {
        var tokenIssuedAt = DateTime.UtcNow.AddMinutes(-5);

        await NewCache().MarkRevokedAsync(_accountId);

        (await NewCache().IsTokenRevokedAsync(_accountId, tokenIssuedAt)).Should().BeTrue();
    }

    /// <summary>
    /// Verifies tokens issued after a revocation cutoff remain valid.
    /// </summary>
    [Fact]
    public async Task IsTokenRevoked_ShouldReturnFalse_ForATokenIssuedAfterTheRevocation()
    {
        await NewCache().MarkRevokedAsync(_accountId);
        var tokenIssuedAfterRevocation = DateTime.UtcNow.AddMinutes(5);

        (await NewCache().IsTokenRevokedAsync(_accountId, tokenIssuedAfterRevocation))
            .Should()
            .BeFalse();
    }

    /// <summary>
    /// Verifies explicit cutoff timestamps are preserved accurately by <see cref="AccountRevocationCache.MarkRevokedAtAsync"/>.
    /// </summary>
    [Fact]
    public async Task MarkRevokedAt_ShouldPreserveTheSpecifiedCutoff()
    {
        var cache = NewCache();
        var cutoff = DateTime.UtcNow.AddMinutes(-2);
        await cache.MarkRevokedAtAsync(_accountId, cutoff);

        (await cache.IsTokenRevokedAsync(_accountId, cutoff.AddMinutes(-1))).Should().BeTrue();
        (await cache.IsTokenRevokedAsync(_accountId, cutoff.AddMinutes(1))).Should().BeFalse();
    }

    /// <summary>
    /// Verifies revoking one account never affects tokens belonging to other accounts.
    /// </summary>
    [Fact]
    public async Task IsTokenRevoked_ShouldNotAffectAnUnrelatedAccount()
    {
        await NewCache().MarkRevokedAsync(_accountId);

        (await NewCache().IsTokenRevokedAsync(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(-5)))
            .Should()
            .BeFalse();
    }

    /// <summary>
    /// Verifies concurrent monotonic max writes preserve the highest revocation timestamp without race regression.
    /// </summary>
    [Fact]
    public async Task SetMaxAsync_ShouldPreserveTheNewestCutoff_WhenWritesRace()
    {
        var adapter = new MemoryCacheService(_sharedCache, NullLogger<MemoryCacheService>.Instance);
        var writes = Enumerable
            .Range(1, 100)
            .Select(value =>
                Task.Run(async () =>
                    await adapter.SetMaxAsync("account-revocation-concurrency", value)
                )
            );

        await Task.WhenAll(writes);

        (await adapter.GetLongAsync("account-revocation-concurrency")).Should().Be(100);
    }
}
