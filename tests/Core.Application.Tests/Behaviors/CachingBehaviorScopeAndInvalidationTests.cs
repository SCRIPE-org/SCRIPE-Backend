using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Core.Application.Tests.Behaviors;

/// <summary>
/// Verifies that <see cref="CachingBehavior{TRequest,TResponse}"/> stamps operational-scope
/// revision tokens into cache keys and invalidates exact cache keys across all tenant users
/// rather than only the mutating operator's user scope.
/// </summary>
public sealed class CachingBehaviorScopeAndInvalidationTests
{
    private sealed record SampleCachedQuery(string Id) : IRequest<Result<string>>, ICacheable
    {
        public string CacheKey => $"Sample:{Id}";
        public TimeSpan? Expiration => TimeSpan.FromMinutes(5);
    }

    private sealed record SampleMutateCommand(string Id) : IRequest<Result>, IInvalidatesCache
    {
        public string[] CacheKeysToInvalidate => [$"Sample:{Id}"];
        public string[] CachePrefixesToInvalidate => [];
    }

    private sealed record SamplePrefixMutateCommand : IRequest<Result>, IInvalidatesCache
    {
        public string[] CachePrefixesToInvalidate => ["Sample:"];
    }

    private sealed class InMemoryTestCacheService : ICacheService
    {
        private readonly Dictionary<string, object?> _store = new(StringComparer.Ordinal);
        private readonly Dictionary<string, long> _longs = new(StringComparer.Ordinal);

        public Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
            where T : class => Task.FromResult(_store.TryGetValue(key, out var v) ? v as T : null);

        public Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            _store[key] = value;
            return Task.CompletedTask;
        }

        public Task<bool> TryAddAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            if (_store.ContainsKey(key))
                return Task.FromResult(false);
            _store[key] = value;
            return Task.FromResult(true);
        }

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            _store.Remove(key);
            return Task.CompletedTask;
        }

        public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
        {
            foreach (
                var k in _store
                    .Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal))
                    .ToList()
            )
            {
                _store.Remove(k);
            }
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(_store.ContainsKey(key));

        public Task<T> GetOrCreateAsync<T>(
            string key,
            Func<Task<T>> factory,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class => factory();

        public Task<long?> GetLongAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(_longs.TryGetValue(key, out var v) ? (long?)v : null);

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
        {
            var next = _longs.TryGetValue(key, out var cur) ? Math.Max(cur, value) : value;
            _longs[key] = next;
            return Task.FromResult(next);
        }
    }

    [Fact]
    public async Task OperationalScopeStampBump_InvalidatesCachedQueryImmediatelyForAffectedUser()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var cache = new InMemoryTestCacheService();
        var stampService = new OperationalScopeCacheStampService(cache);

        var user = BuildUser(userId, tenantId);
        var behavior = new CachingBehavior<SampleCachedQuery, Result<string>>(
            cache,
            user,
            NullLogger<CachingBehavior<SampleCachedQuery, Result<string>>>.Instance
        );

        var calls = 0;
        var first = await behavior.Handle(
            new SampleCachedQuery("42"),
            () => Task.FromResult(Result.Success($"v{++calls}")),
            CancellationToken.None
        );
        var second = await behavior.Handle(
            new SampleCachedQuery("42"),
            () => Task.FromResult(Result.Success($"v{++calls}")),
            CancellationToken.None
        );

        first.Value.Should().Be("v1");
        second.Value.Should().Be("v1");

        await stampService.BumpAsync(userId, tenantId);

        var afterRevoke = await behavior.Handle(
            new SampleCachedQuery("42"),
            () => Task.FromResult(Result.Success($"v{++calls}")),
            CancellationToken.None
        );
        afterRevoke.Value.Should().Be("v2");
    }

    [Fact]
    public async Task ExactKeyInvalidation_EvictsOtherUsersInSameTenantWithoutEvictingForeignTenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var readerAId = Guid.NewGuid();
        var writerAId = Guid.NewGuid();
        var readerBId = Guid.NewGuid();
        var cache = new InMemoryTestCacheService();

        var readerABehavior = new CachingBehavior<SampleCachedQuery, Result<string>>(
            cache,
            BuildUser(readerAId, tenantA),
            NullLogger<CachingBehavior<SampleCachedQuery, Result<string>>>.Instance
        );
        var readerBBehavior = new CachingBehavior<SampleCachedQuery, Result<string>>(
            cache,
            BuildUser(readerBId, tenantB),
            NullLogger<CachingBehavior<SampleCachedQuery, Result<string>>>.Instance
        );
        var writerABehavior = new CachingBehavior<SampleMutateCommand, Result>(
            cache,
            BuildUser(writerAId, tenantA),
            NullLogger<CachingBehavior<SampleMutateCommand, Result>>.Instance
        );

        var callsA = 0;
        var callsB = 0;
        (
            await readerABehavior.Handle(
                new("item-1"),
                () => Task.FromResult(Result.Success($"A{++callsA}")),
                default
            )
        )
            .Value.Should()
            .Be("A1");
        (
            await readerBBehavior.Handle(
                new("item-1"),
                () => Task.FromResult(Result.Success($"B{++callsB}")),
                default
            )
        )
            .Value.Should()
            .Be("B1");

        await writerABehavior.Handle(
            new("item-1"),
            () => Task.FromResult(Result.Success()),
            default
        );

        (
            await readerABehavior.Handle(
                new("item-1"),
                () => Task.FromResult(Result.Success($"A{++callsA}")),
                default
            )
        )
            .Value.Should()
            .Be("A2");
        (
            await readerBBehavior.Handle(
                new("item-1"),
                () => Task.FromResult(Result.Success($"B{++callsB}")),
                default
            )
        )
            .Value.Should()
            .Be("B1");
    }

    [Fact]
    public async Task PrefixInvalidation_EvictsAffectedTenantOnly_WithoutEvictingForeignTenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var readerAId = Guid.NewGuid();
        var writerAId = Guid.NewGuid();
        var readerBId = Guid.NewGuid();
        var cache = new InMemoryTestCacheService();

        var readerABehavior = new CachingBehavior<SampleCachedQuery, Result<string>>(
            cache,
            BuildUser(readerAId, tenantA),
            NullLogger<CachingBehavior<SampleCachedQuery, Result<string>>>.Instance
        );
        var readerBBehavior = new CachingBehavior<SampleCachedQuery, Result<string>>(
            cache,
            BuildUser(readerBId, tenantB),
            NullLogger<CachingBehavior<SampleCachedQuery, Result<string>>>.Instance
        );
        var writerABehavior = new CachingBehavior<SamplePrefixMutateCommand, Result>(
            cache,
            BuildUser(writerAId, tenantA),
            NullLogger<CachingBehavior<SamplePrefixMutateCommand, Result>>.Instance
        );

        var callsA = 0;
        var callsB = 0;
        (
            await readerABehavior.Handle(
                new("item-9"),
                () => Task.FromResult(Result.Success($"A{++callsA}")),
                default
            )
        )
            .Value.Should()
            .Be("A1");
        (
            await readerBBehavior.Handle(
                new("item-9"),
                () => Task.FromResult(Result.Success($"B{++callsB}")),
                default
            )
        )
            .Value.Should()
            .Be("B1");

        await writerABehavior.Handle(
            new SamplePrefixMutateCommand(),
            () => Task.FromResult(Result.Success()),
            default
        );

        // Tenant A prefix was invalidated; Tenant B cache entry remains intact
        (
            await readerABehavior.Handle(
                new("item-9"),
                () => Task.FromResult(Result.Success($"A{++callsA}")),
                default
            )
        )
            .Value.Should()
            .Be("A2");
        (
            await readerBBehavior.Handle(
                new("item-9"),
                () => Task.FromResult(Result.Success($"B{++callsB}")),
                default
            )
        )
            .Value.Should()
            .Be("B1");
    }

    private static ICurrentUser BuildUser(Guid userId, Guid tenantId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(userId);
        user.EffectiveTenantId.Returns(tenantId);
        user.IsOperationalUser.Returns(true);
        user.Permissions.Returns(Array.Empty<string>());
        return user;
    }
}
