using AstraFlow.Assertions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Entitlements.Application.Tests.Services;

/// <summary>
/// Verifies negative-cache hit behavior, single-flight cold-load locking, and batch flag
/// evaluation in <see cref="FeatureChecker"/>.
/// </summary>
public sealed class FeatureCheckerCachingTests
{
    private static (
        FeatureChecker Sut,
        FeatureCache Cache,
        IFeatureRepository FeatureRepo,
        IFeatureOverrideRepository OverrideRepo,
        ISubscriptionRepository SubscriptionRepo
    ) CreateSut()
    {
        var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var cache = new FeatureCache(memoryCache, NullLogger<FeatureCache>.Instance);
        var featureRepo = Substitute.For<IFeatureRepository>();
        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        var subscriptionRepo = Substitute.For<ISubscriptionRepository>();

        overrideRepo.GetByTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        subscriptionRepo
            .GetActiveForTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var services = new ServiceCollection();
        services.AddScoped(_ => featureRepo);
        services.AddScoped(_ => overrideRepo);
        services.AddScoped(_ => subscriptionRepo);
        var provider = services.BuildServiceProvider();

        var sut = new FeatureChecker(cache, provider, NullLogger<FeatureChecker>.Instance);
        return (sut, cache, featureRepo, overrideRepo, subscriptionRepo);
    }

    [Fact]
    public async Task ResolveValue_DoesNotReloadCache_WhenCachedTenantDictionaryMissesUnknownFeatureFlag()
    {
        var (sut, cache, featureRepo, _, _) = CreateSut();
        var tenantId = Guid.NewGuid();
        cache.Set(
            tenantId,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["CRM.Access"] = "true",
            }
        );

        var first = await sut.IsEnabledAsync(tenantId, "Unknown.Deleted.Flag");
        var second = await sut.IsEnabledAsync(tenantId, "Unknown.Deleted.Flag");

        first.Should().BeFalse();
        second.Should().BeFalse();
        await featureRepo.DidNotReceive().GetAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IsEnabledAsync_UsesSingleFlightLock_When20ConcurrentColdRequestsArrive()
    {
        var (sut, _, featureRepo, _, _) = CreateSut();
        var tenantId = Guid.NewGuid();
        var gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var loadCalls = 0;

        featureRepo
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                Interlocked.Increment(ref loadCalls);
                await gate.Task;
                return (IReadOnlyList<Feature>)
                    [
                        new Feature
                        {
                            Id = Guid.NewGuid(),
                            Name = "CRM.Access",
                            ValueType = FeatureValueType.Boolean,
                            DefaultValue = "true",
                            Module = "CRM",
                        },
                    ];
            });

        var tasks = Enumerable
            .Range(0, 20)
            .Select(_ => Task.Run(() => sut.IsEnabledAsync(tenantId, "CRM.Access")))
            .ToArray();

        // Give concurrent tasks a moment to queue on the single-flight lock before releasing the DB load.
        await Task.Delay(100);
        gate.SetResult(true);

        var results = await Task.WhenAll(tasks);

        results.Should().AllBeEquivalentTo(true);
        loadCalls.Should().Be(1);
    }

    [Fact]
    public async Task GetEnabledFlagsAsync_EvaluatesMultipleFlags_WithoutExtraDbLoads()
    {
        var (sut, _, featureRepo, _, _) = CreateSut();
        var tenantId = Guid.NewGuid();
        featureRepo
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns([
                new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = "CRM.Access",
                    ValueType = FeatureValueType.Boolean,
                    DefaultValue = "true",
                    Module = "CRM",
                },
                new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = "CRM.Pipelines",
                    ValueType = FeatureValueType.Boolean,
                    DefaultValue = "true",
                    Module = "CRM",
                },
                new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = "Academy.Disabled",
                    ValueType = FeatureValueType.Boolean,
                    DefaultValue = "false",
                    Module = "Academy",
                },
            ]);

        var first = await sut.GetEnabledFlagsAsync(
            tenantId,
            ["CRM.Access", "CRM.Pipelines", "Academy.Disabled", "Unknown.Missing"]
        );
        var second = await sut.GetEnabledFlagsAsync(tenantId, ["crm.pipelines", "Unknown.Missing"]);
        var empty = await sut.GetEnabledFlagsAsync(tenantId, []);

        first.Should().Contain("CRM.Access");
        first.Should().Contain("CRM.Pipelines");
        first.Should().NotContain("Academy.Disabled");
        first.Should().NotContain("Unknown.Missing");
        second.Should().BeEquivalentTo(["crm.pipelines"]);
        empty.Should().BeEmpty();
        await featureRepo.Received(1).GetAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoadAndCacheAllFeaturesAsync_RethrowsOperationCanceledException_WithoutCachingEmptyResult()
    {
        var (sut, cache, featureRepo, _, _) = CreateSut();
        var tenantId = Guid.NewGuid();
        using var cts = new CancellationTokenSource();

        featureRepo
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var token = call.Arg<CancellationToken>();
                await Task.Yield();
                cts.Cancel();
                token.ThrowIfCancellationRequested();
                return (IReadOnlyList<Feature>)[];
            });

        Func<Task> act = () => sut.IsEnabledAsync(tenantId, "CRM.Access", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        cache.Get(tenantId).Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoadFeaturesSingleFlightAsync_DoesNotWriteStaleCache_WhenInvalidatedMidLoad(
        bool invalidateAll
    )
    {
        var (sut, cache, featureRepo, _, _) = CreateSut();
        var tenantId = Guid.NewGuid();
        var loadStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releaseFirstLoad = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var callCount = 0;

        featureRepo
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                var current = Interlocked.Increment(ref callCount);
                if (current == 1)
                {
                    loadStarted.TrySetResult(true);
                    await releaseFirstLoad.Task;
                    return (IReadOnlyList<Feature>)
                        [
                            new Feature
                            {
                                Id = Guid.NewGuid(),
                                Name = "CRM.Access",
                                ValueType = FeatureValueType.Boolean,
                                DefaultValue = "false",
                                Module = "CRM",
                            },
                        ];
                }

                return (IReadOnlyList<Feature>)
                    [
                        new Feature
                        {
                            Id = Guid.NewGuid(),
                            Name = "CRM.Access",
                            ValueType = FeatureValueType.Boolean,
                            DefaultValue = "true",
                            Module = "CRM",
                        },
                    ];
            });

        var inFlight = sut.IsEnabledAsync(tenantId, "CRM.Access");
        await loadStarted.Task;

        if (invalidateAll)
        {
            cache.InvalidateAll();
        }
        else
        {
            cache.InvalidateTenant(tenantId);
        }

        releaseFirstLoad.SetResult(true);
        var staleResult = await inFlight;
        staleResult.Should().BeFalse();
        cache.Get(tenantId).Should().BeNull();

        var freshResult = await sut.IsEnabledAsync(tenantId, "CRM.Access");
        freshResult.Should().BeTrue();
        await featureRepo.Received(2).GetAllAsync(Arg.Any<CancellationToken>());
    }
}
