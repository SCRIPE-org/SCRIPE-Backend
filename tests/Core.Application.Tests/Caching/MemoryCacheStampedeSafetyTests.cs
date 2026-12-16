using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Core.Application.Tests.Caching;

/// <summary>
/// Verifies <see cref="MemoryCacheService"/> striped locking prevents <see cref="ObjectDisposedException"/>
/// under concurrent eviction/stampede races and <see cref="CachingBehavior{TRequest,TResponse}"/> bumps
/// the global navigation stamp for subscription mutations.
/// </summary>
public sealed class MemoryCacheStampedeSafetyTests
{
    private sealed record SampleSubscriptionMutationCommand : IRequest<Result>, IInvalidatesCache
    {
        public string[] CachePrefixesToInvalidate => ["Subscriptions:", "AuthorizedNavigation:"];
    }

    [Fact]
    public async Task MemoryCacheService_ConcurrentGetOrCreateAndRemove_NeverThrowsObjectDisposedException()
    {
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var service = new MemoryCacheService(memoryCache, NullLogger<MemoryCacheService>.Instance);

        var tasks = new List<Task>();
        for (var i = 0; i < 40; i++)
        {
            var iteration = i;
            tasks.Add(
                Task.Run(async () =>
                {
                    var key = $"hot:key:{iteration % 4}";
                    var value = await service.GetOrCreateAsync(
                        key,
                        async () =>
                        {
                            await Task.Delay(2);
                            return $"val-{iteration}";
                        },
                        TimeSpan.FromMilliseconds(20)
                    );
                    value.Should().NotBeNullOrWhiteSpace();
                    if (iteration % 3 == 0)
                    {
                        await service.RemoveAsync(key);
                    }
                })
            );
        }

        await Task.WhenAll(tasks);
    }

    [Fact]
    public async Task CachingBehavior_SubscriptionMutation_BumpsGlobalNavigationStamp()
    {
        var cache = Substitute.For<ICacheService>();
        var navStamp = Substitute.For<INavigationCacheStampService>();
        var sp = Substitute.For<IServiceProvider>();
        sp.GetService(typeof(INavigationCacheStampService)).Returns(navStamp);

        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.EffectiveTenantId.Returns(Guid.NewGuid());
        user.IncludeChildTenants.Returns(false);

        var behavior = new CachingBehavior<SampleSubscriptionMutationCommand, Result>(
            cache,
            user,
            NullLogger<CachingBehavior<SampleSubscriptionMutationCommand, Result>>.Instance,
            sp
        );

        var result = await behavior.Handle(
            new SampleSubscriptionMutationCommand(),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await navStamp.Received(1).BumpGlobalAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MemoryCacheService_RapidRemoveAndReinsert_NeverOrphansKeyFromPrefixInvalidation()
    {
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var service = new MemoryCacheService(memoryCache, NullLogger<MemoryCacheService>.Instance);

        const string prefix = "t=tenantA:Permissions:";
        const string key = $"{prefix}TenantEntitlements:tenantA";

        for (var iteration = 0; iteration < 100; iteration++)
        {
            await service.SetAsync(key, $"v1-{iteration}");
            await service.RemoveByPrefixAsync(prefix);
            await service.SetAsync(key, $"v2-{iteration}");

            // Yield so delayed IMemoryCache PostEvictionCallbacks from the first removal
            // drain onto ThreadPool threads before the second prefix invalidation.
            await Task.Yield();
            await service.RemoveByPrefixAsync(prefix);

            (await service.ExistsAsync(key)).Should().BeFalse($"iteration {iteration}");
        }
    }
}
