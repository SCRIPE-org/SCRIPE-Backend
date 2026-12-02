using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Plugins.Application.Abstractions;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;
using Plugins.Infrastructure.BackgroundJobs;
using Xunit;

namespace Plugins.Application.Tests;

public sealed class PluginHealthCheckJobTests
{
    private readonly IPluginInstallationRepository _installationRepo =
        Substitute.For<IPluginInstallationRepository>();
    private readonly IPluginsUnitOfWork _uow = Substitute.For<IPluginsUnitOfWork>();
    private readonly IHttpClientFactory _httpClientFactory = Substitute.For<IHttpClientFactory>();
    private readonly ILogger<PluginHealthCheckJob> _logger = Substitute.For<
        ILogger<PluginHealthCheckJob>
    >();

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 5)] // 5m
    [InlineData(2, 10)] // 10m
    [InlineData(3, 30)] // 30m
    [InlineData(5, 30)] // 30m
    [InlineData(6, 120)] // 2h
    [InlineData(10, 120)] // 2h
    [InlineData(11, 360)] // 6h
    [InlineData(20, 360)] // 6h
    [InlineData(21, 1440)] // 24h
    [InlineData(50, 1440)] // 24h
    public void GetBackoffDuration_ShouldReturnCorrectExponentialTiers(
        int fails,
        int expectedMinutes
    )
    {
        var duration = PluginHealthCheckJob.GetBackoffDuration(fails);
        duration.TotalMinutes.Should().Be(expectedMinutes);
    }

    [Fact]
    public void IsDueForCheck_FreshInstallation_ShouldReturnTrue()
    {
        var installation = new PluginInstallation
        {
            Id = Guid.NewGuid(),
            LastHealthCheckAt = null,
            ConsecutiveHealthCheckFails = 0,
        };

        var isDue = PluginHealthCheckJob.IsDueForCheck(installation, DateTime.UtcNow, 0, 6, 25);
        isDue.Should().BeTrue();
    }

    [Fact]
    public void IsDueForCheck_HealthyInstallation_RespectsShardAndStaleWindow()
    {
        var utcNow = DateTime.UtcNow;
        var installation = new PluginInstallation
        {
            Id = Guid.NewGuid(),
            LastHealthCheckAt = utcNow.AddMinutes(-10),
            ConsecutiveHealthCheckFails = 0,
        };

        var matchingShard = Math.Abs(installation.Id.GetHashCode() % 6);
        var nonMatchingShard = (matchingShard + 1) % 6;

        // 1. Within stale window (10m < 25m), matching shard -> due
        PluginHealthCheckJob
            .IsDueForCheck(installation, utcNow, matchingShard, 6, 25)
            .Should()
            .BeTrue();

        // 2. Within stale window (10m < 25m), non-matching shard -> NOT due
        PluginHealthCheckJob
            .IsDueForCheck(installation, utcNow, nonMatchingShard, 6, 25)
            .Should()
            .BeFalse();

        // 3. Stale window exceeded (30m >= 25m), non-matching shard -> due
        var staleInstallation = new PluginInstallation
        {
            Id = installation.Id,
            LastHealthCheckAt = utcNow.AddMinutes(-30),
            ConsecutiveHealthCheckFails = 0,
        };
        PluginHealthCheckJob
            .IsDueForCheck(staleInstallation, utcNow, nonMatchingShard, 6, 25)
            .Should()
            .BeTrue();
    }

    [Fact]
    public void IsDueForCheck_CircuitOpen_SuppressesChecksUntilBackoffElapsed()
    {
        var utcNow = DateTime.UtcNow;
        var installation = new PluginInstallation
        {
            Id = Guid.NewGuid(),
            ConsecutiveHealthCheckFails = 3, // 30 min backoff
        };

        // 10 minutes elapsed: circuit is OPEN, should NOT probe
        installation.LastHealthCheckAt = utcNow.AddMinutes(-10);
        PluginHealthCheckJob.IsDueForCheck(installation, utcNow, 0, 6, 25).Should().BeFalse();

        // 20 minutes elapsed: circuit is OPEN, should NOT probe
        installation.LastHealthCheckAt = utcNow.AddMinutes(-20);
        PluginHealthCheckJob.IsDueForCheck(installation, utcNow, 0, 6, 25).Should().BeFalse();

        // 30 minutes elapsed: backoff expired, trial probe allowed!
        installation.LastHealthCheckAt = utcNow.AddMinutes(-30);
        PluginHealthCheckJob.IsDueForCheck(installation, utcNow, 0, 6, 25).Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_WhenSimulateDevMocksEnabled_ShouldMarkHealthyWithoutNetworkCall()
    {
        // Arrange
        var installation = new PluginInstallation
        {
            Id = Guid.NewGuid(),
            HealthCheckPassing = false,
            ConsecutiveHealthCheckFails = 2,
            LastHealthCheckAt = null,
            PluginDefinition = new PluginDefinition
            {
                Id = Guid.NewGuid(),
                Key = "scripe.tactics-board-pro",
                Name = "Tactics Board AI Pro",
                Tier = PluginTier.Tier2,
                BaseUrl = "https://tactics-board-ai.scripe.io/api",
            },
        };

        _installationRepo
            .GetActiveTier2ForHealthCheckAsync(Arg.Any<CancellationToken>())
            .Returns(new List<PluginInstallation> { installation });

        var options = Options.Create(
            new PluginHealthCheckOptions { Enabled = true, SimulateDevMocks = true }
        );

        var job = new PluginHealthCheckJob(
            _installationRepo,
            _uow,
            _httpClientFactory,
            _logger,
            options
        );

        // Act
        await job.ExecuteAsync(CancellationToken.None);

        // Assert
        installation.HealthCheckPassing.Should().BeTrue();
        installation.ConsecutiveHealthCheckFails.Should().Be(0);
        installation.LastHealthCheckAt.Should().NotBeNull();

        _installationRepo.Received(1).Update(installation);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_WhenDisabledInOptions_ShouldSkipExecution()
    {
        // Arrange
        var options = Options.Create(new PluginHealthCheckOptions { Enabled = false });
        var job = new PluginHealthCheckJob(
            _installationRepo,
            _uow,
            _httpClientFactory,
            _logger,
            options
        );

        // Act
        await job.ExecuteAsync(CancellationToken.None);

        // Assert
        await _installationRepo
            .DidNotReceive()
            .GetActiveTier2ForHealthCheckAsync(Arg.Any<CancellationToken>());
    }
}
