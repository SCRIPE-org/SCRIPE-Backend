using AwesomeAssertions;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Application.Tests;

/// <summary>
/// Regression coverage for SF-6: a revoked device/session must reject the already-issued access
/// token on its next request, not just stop it from being refreshed later.
/// </summary>
public sealed class AccountRevocationCacheTests
{
    private readonly AccountRevocationCache _cache =
        new(new MemoryCache(new MemoryCacheOptions()));
    private readonly Guid _accountId = Guid.NewGuid();

    [Fact]
    public void IsTokenRevoked_ShouldReturnFalse_WhenAccountWasNeverMarked()
    {
        _cache.IsTokenRevoked(_accountId, DateTime.UtcNow).Should().BeFalse();
    }

    [Fact]
    public void IsTokenRevoked_ShouldReturnTrue_ForATokenIssuedBeforeTheRevocation()
    {
        var tokenIssuedAt = DateTime.UtcNow.AddMinutes(-5);

        _cache.MarkRevoked(_accountId);

        _cache.IsTokenRevoked(_accountId, tokenIssuedAt).Should().BeTrue();
    }

    [Fact]
    public void IsTokenRevoked_ShouldReturnFalse_ForATokenIssuedAfterTheRevocation()
    {
        _cache.MarkRevoked(_accountId);
        var tokenIssuedAfterRevocation = DateTime.UtcNow.AddMinutes(5);

        _cache.IsTokenRevoked(_accountId, tokenIssuedAfterRevocation).Should().BeFalse();
    }

    [Fact]
    public void IsTokenRevoked_ShouldNotAffectAnUnrelatedAccount()
    {
        _cache.MarkRevoked(_accountId);

        _cache.IsTokenRevoked(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(-5)).Should().BeFalse();
    }
}
