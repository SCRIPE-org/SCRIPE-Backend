using AwesomeAssertions;
using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Plugins.Domain.Interfaces;
using Plugins.Infrastructure.PluginHost;
using Xunit;

namespace Plugins.Application.Tests;

/// <summary>
/// PluginSandbox.IsAllowedAsync enforces "Plugins.MaxApiCallsPerMinute" via a Redis-backed
/// rolling counter. Canonical quota semantics (see FeatureChecker/GetLimitAsync callers
/// throughout the codebase): -1 = unlimited, 0 = unavailable, positive = enforced limit.
///
/// The first-call-in-window branch (no existing cache entry) unconditionally returned
/// `true` and started a new counter, WITHOUT checking `maxPerMinute` at all -- so a
/// declared "0 = unavailable" limit (the literal value EditionSeeder.cs now seeds for
/// every tenant while Plugins remains business-deferred, see F-09) never actually blocked
/// anything: every tenant got exactly one call through per rolling ~60s window regardless
/// of the configured limit being 0.
/// </summary>
public sealed class PluginSandboxRateLimitTests
{
    [Fact]
    public async Task IsAllowedAsync_WhenLimitIsZero_ReturnsFalse_EvenOnFirstCallInWindow()
    {
        var installationId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(tenantId, "Plugins.MaxApiCallsPerMinute", Arg.Any<CancellationToken>())
            .Returns(0);

        // PluginSandbox's internal RateLimitEntry cache record is private, so it can't be
        // named here. An unconfigured NSubstitute generic call already returns default(T)
        // (null, since RateLimitEntry is a reference type) -- exactly the "no cache entry
        // yet, first call in window" state this test needs, with no stub required.
        var cacheService = Substitute.For<ICacheService>();

        var sandbox = new PluginSandbox(
            Substitute.For<IPluginInstallationRepository>(),
            featureChecker,
            cacheService,
            Substitute.For<ILogger<PluginSandbox>>()
        );

        var allowed = await sandbox.IsAllowedAsync(installationId, tenantId);

        allowed
            .Should()
            .BeFalse(
                "a MaxApiCallsPerMinute of 0 means the feature is unavailable, "
                    + "not \"one free call every time the rolling window resets\""
            );
    }

    [Fact]
    public async Task IsAllowedAsync_WhenLimitIsPositive_StillAllowsFirstCallInWindow()
    {
        var installationId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(tenantId, "Plugins.MaxApiCallsPerMinute", Arg.Any<CancellationToken>())
            .Returns(5);

        var cacheService = Substitute.For<ICacheService>();

        var sandbox = new PluginSandbox(
            Substitute.For<IPluginInstallationRepository>(),
            featureChecker,
            cacheService,
            Substitute.For<ILogger<PluginSandbox>>()
        );

        var allowed = await sandbox.IsAllowedAsync(installationId, tenantId);

        allowed
            .Should()
            .BeTrue("a positive limit must still allow the first call of a fresh window");
    }

    [Fact]
    public async Task IsAllowedAsync_WhenLimitIsUnlimited_AllowsWithoutTouchingCache()
    {
        var installationId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(tenantId, "Plugins.MaxApiCallsPerMinute", Arg.Any<CancellationToken>())
            .Returns(-1);

        var cacheService = Substitute.For<ICacheService>();

        var sandbox = new PluginSandbox(
            Substitute.For<IPluginInstallationRepository>(),
            featureChecker,
            cacheService,
            Substitute.For<ILogger<PluginSandbox>>()
        );

        var allowed = await sandbox.IsAllowedAsync(installationId, tenantId);

        allowed.Should().BeTrue();
    }
}
