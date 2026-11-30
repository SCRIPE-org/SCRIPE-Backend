using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Core.Application.Tests.Services;

/// <summary>
/// Unit tests for durable <see cref="SequenceGenerator"/> (<c>RP-13</c>) and canonical
/// <see cref="QrCodeGenerator"/> (<c>RP-02</c>).
/// </summary>
public sealed class SequenceGeneratorTests
{
    [Fact]
    public async Task NextAsync_IsolatesTenants_RespectsResetPeriods_AndPersistsAcrossScopes()
    {
        var dbName = $"seq-{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddSingleton(new DatabaseOptions());
        services.AddDbContext<CoreDbContext>(opts => opts.UseInMemoryDatabase(dbName));
        services.AddSingleton<ISequenceGenerator, SequenceGenerator>();

        await using var provider = services.BuildServiceProvider();
        var generator = provider.GetRequiredService<ISequenceGenerator>();

        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var year = DateTime.UtcNow.ToString("yyyy");

        (
            await generator.NextAsync(
                tenantA,
                "ACADEMY-ATHLETE",
                "ATH-{00000}",
                SequenceResetPeriod.None
            )
        )
            .Should()
            .Be("ATH-00001");
        (
            await generator.NextAsync(
                tenantA,
                "ACADEMY-ATHLETE",
                "ATH-{00000}",
                SequenceResetPeriod.None
            )
        )
            .Should()
            .Be("ATH-00002");
        (
            await generator.NextAsync(
                tenantB,
                "ACADEMY-ATHLETE",
                "ATH-{00000}",
                SequenceResetPeriod.None
            )
        )
            .Should()
            .Be("ATH-00001");
        (await generator.NextAsync(tenantA, "INV", "INV-{YYYY}-{0000}", SequenceResetPeriod.Yearly))
            .Should()
            .Be($"INV-{year}-0001");
        (await generator.NextAsync("GLOBAL-BATCH", "BAT-{YYYY}-{000}"))
            .Should()
            .Be($"BAT-{year}-001");

        // Fresh ServiceProvider pointing to the same persisted DB confirms durable state across host restarts.
        var restartServices = new ServiceCollection();
        restartServices.AddSingleton(new DatabaseOptions());
        restartServices.AddDbContext<CoreDbContext>(opts => opts.UseInMemoryDatabase(dbName));
        restartServices.AddSingleton<ISequenceGenerator, SequenceGenerator>();

        await using var restartProvider = restartServices.BuildServiceProvider();
        var restartedGenerator = restartProvider.GetRequiredService<ISequenceGenerator>();
        (
            await restartedGenerator.NextAsync(
                tenantA,
                "ACADEMY-ATHLETE",
                "ATH-{00000}",
                SequenceResetPeriod.None
            )
        )
            .Should()
            .Be("ATH-00003");
    }

    [Fact]
    public async Task EnsureFloorAsync_SetsMinimumFloor_WithoutEverRegressingHigherCounters()
    {
        var dbName = $"seq-floor-{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddSingleton(new DatabaseOptions());
        services.AddDbContext<CoreDbContext>(opts => opts.UseInMemoryDatabase(dbName));
        services.AddSingleton<ISequenceGenerator, SequenceGenerator>();

        await using var provider = services.BuildServiceProvider();
        var generator = provider.GetRequiredService<ISequenceGenerator>();
        var tenantId = Guid.NewGuid();

        await generator.EnsureFloorAsync(tenantId, "ACADEMY-ATHLETE", 42, SequenceResetPeriod.None);
        (
            await generator.NextAsync(
                tenantId,
                "ACADEMY-ATHLETE",
                "ATH-{00000}",
                SequenceResetPeriod.None
            )
        )
            .Should()
            .Be("ATH-00043");

        // Lower floor must never reset or decrease an existing counter.
        await generator.EnsureFloorAsync(tenantId, "ACADEMY-ATHLETE", 10, SequenceResetPeriod.None);
        (
            await generator.NextAsync(
                tenantId,
                "ACADEMY-ATHLETE",
                "ATH-{00000}",
                SequenceResetPeriod.None
            )
        )
            .Should()
            .Be("ATH-00044");
    }

    [Fact]
    public async Task NextAsync_FailsLoudly_WhenCoreDbContextMissingInScope()
    {
        var services = new ServiceCollection();
        await using var provider = services.BuildServiceProvider();
        var generator = new SequenceGenerator(provider.GetRequiredService<IServiceScopeFactory>());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            generator.NextAsync(
                Guid.NewGuid(),
                "ACADEMY-ATHLETE",
                "ATH-{00000}",
                SequenceResetPeriod.None
            )
        );
    }

    [Fact]
    public void QrCodeGenerator_ReturnsValidPngDataUri_AndRejectsInvalidInput()
    {
        var generator = new QrCodeGenerator();

        var uri = generator.GeneratePngDataUri("https://academy.scripe.test/card/tok-123");

        uri.Should().StartWith("data:image/png;base64,");
        var pngBytes = Convert.FromBase64String(uri["data:image/png;base64,".Length..]);
        pngBytes.Length.Should().BeGreaterThan(8);
        // Standard PNG magic header: 0x89 'P' 'N' 'G'
        pngBytes[0].Should().Be(0x89);
        pngBytes[1].Should().Be((byte)'P');
        pngBytes[2].Should().Be((byte)'N');
        pngBytes[3].Should().Be((byte)'G');

        Assert.Throws<ArgumentException>(() => generator.GeneratePngDataUri("   "));
        Assert.Throws<ArgumentOutOfRangeException>(() => generator.GeneratePngDataUri("abc", 0));
    }
}
