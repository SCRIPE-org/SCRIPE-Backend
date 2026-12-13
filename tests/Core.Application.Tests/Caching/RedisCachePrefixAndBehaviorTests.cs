using System.Net;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Core.Infrastructure.Settings;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using StackExchange.Redis;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Core.Application.Tests.Caching;

/// <summary>
/// Verifies <see cref="RedisCacheService"/> instance-name key qualification across direct Redis
/// operations, <see cref="CachingBehavior{TRequest,TResponse}"/> skipping invalidation on failed
/// or replayed <see cref="Result"/> responses, and shared EN/AR <c>sudo.*</c> localization keys.
/// </summary>
public sealed class RedisCachePrefixAndBehaviorTests
{
    private sealed record SampleInvalidatingCommand : IRequest<Result>, IInvalidatesCache
    {
        public string[] CacheKeysToInvalidate => ["Sample:1"];
        public string[] CachePrefixesToInvalidate => ["Roles:", "Permissions:"];
    }

    private sealed record SampleTypedInvalidatingCommand : IRequest<Result<bool>>, IInvalidatesCache
    {
        public string[] CachePrefixesToInvalidate => ["Roles:"];
    }

    private sealed record SampleCachedQuery : IRequest<Result<string>>, ICacheable
    {
        public string CacheKey => "Roles:sample-1";
        public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
    }

    private sealed record SampleUserGroupNavInvalidatingCommand
        : IRequest<Result>,
            IInvalidatesCache
    {
        public string[] CachePrefixesToInvalidate => ["UserGroup:", "AuthorizedNavigation:"];
    }

    private static async IAsyncEnumerable<RedisKey> ToAsyncEnumerable(IEnumerable<RedisKey> keys)
    {
        foreach (var k in keys)
        {
            await Task.Yield();
            yield return k;
        }
    }

    [Fact]
    public async Task RedisCacheService_RemoveByPrefixAsync_QualifiesPatternWithConfiguredInstanceName()
    {
        var distributedCache = Substitute.For<IDistributedCache>();
        var mux = Substitute.For<IConnectionMultiplexer>();
        var server = Substitute.For<IServer>();
        var db = Substitute.For<IDatabase>();
        var endpoint = new DnsEndPoint("localhost", 6379);

        RedisKey[] matchedKeys = ["scripe:Roles:all", "scripe:Roles:tenant:1"];
        mux.GetEndPoints(Arg.Any<bool>()).Returns([endpoint]);
        mux.GetServer(endpoint, Arg.Any<object?>()).Returns(server);
        mux.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(db);
        mux.GetHashSlot(Arg.Any<RedisKey>()).Returns(0);
        server
            .KeysAsync(
                Arg.Any<int>(),
                Arg.Is<RedisValue>(p => p == "scripe:Roles:*"),
                Arg.Any<int>(),
                Arg.Any<long>(),
                Arg.Any<int>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(ToAsyncEnumerable(matchedKeys));

        var service = new RedisCacheService(
            distributedCache,
            mux,
            NullLogger<RedisCacheService>.Instance,
            MsOptions.Create(new CacheSettings { InstanceName = "scripe:" })
        );

        await service.RemoveByPrefixAsync("Roles:", CancellationToken.None);

        server
            .Received(1)
            .KeysAsync(
                Arg.Any<int>(),
                Arg.Is<RedisValue>(p => p == "scripe:Roles:*"),
                Arg.Any<int>(),
                Arg.Any<long>(),
                Arg.Any<int>(),
                Arg.Any<CommandFlags>()
            );
        await db.Received(1)
            .KeyDeleteAsync(
                Arg.Is<RedisKey[]>(keys => keys.SequenceEqual(matchedKeys)),
                Arg.Any<CommandFlags>()
            );
    }

    [Fact]
    public async Task RedisCacheService_RemoveByPrefixAsync_GroupsDeletesByHashSlotAcrossClusterNodes()
    {
        var distributedCache = Substitute.For<IDistributedCache>();
        var mux = Substitute.For<IConnectionMultiplexer>();
        var primaryA = Substitute.For<IServer>();
        var primaryB = Substitute.For<IServer>();
        var replica = Substitute.For<IServer>();
        var db = Substitute.For<IDatabase>();
        var epA = new DnsEndPoint("node-a", 6379);
        var epB = new DnsEndPoint("node-b", 6379);
        var epRep = new DnsEndPoint("node-rep", 6379);

        primaryA.IsConnected.Returns(true);
        primaryB.IsConnected.Returns(true);
        replica.IsConnected.Returns(true);
        replica.IsReplica.Returns(true);

        RedisKey k1 = "app:Roles:k1";
        RedisKey k2 = "app:Roles:k2";
        RedisKey k3 = "app:Roles:k3";

        mux.GetEndPoints(Arg.Any<bool>()).Returns([epA, epRep, epB]);
        mux.GetServer(epA, Arg.Any<object?>()).Returns(primaryA);
        mux.GetServer(epB, Arg.Any<object?>()).Returns(primaryB);
        mux.GetServer(epRep, Arg.Any<object?>()).Returns(replica);
        mux.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(db);
        mux.GetHashSlot(k1).Returns(100);
        mux.GetHashSlot(k2).Returns(100);
        mux.GetHashSlot(k3).Returns(900);

        primaryA
            .KeysAsync(
                Arg.Any<int>(),
                Arg.Any<RedisValue>(),
                Arg.Any<int>(),
                Arg.Any<long>(),
                Arg.Any<int>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(ToAsyncEnumerable([k1, k2]));
        primaryB
            .KeysAsync(
                Arg.Any<int>(),
                Arg.Any<RedisValue>(),
                Arg.Any<int>(),
                Arg.Any<long>(),
                Arg.Any<int>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(ToAsyncEnumerable([k3]));

        var service = new RedisCacheService(
            distributedCache,
            mux,
            NullLogger<RedisCacheService>.Instance
        );

        await service.RemoveByPrefixAsync("Roles:", CancellationToken.None);

        // Replica must never be scanned; k1+k2 deleted in one same-slot batch, k3 deleted singly
        replica
            .DidNotReceive()
            .KeysAsync(
                Arg.Any<int>(),
                Arg.Any<RedisValue>(),
                Arg.Any<int>(),
                Arg.Any<long>(),
                Arg.Any<int>(),
                Arg.Any<CommandFlags>()
            );
        await db.Received(1)
            .KeyDeleteAsync(
                Arg.Is<RedisKey[]>(keys => keys.Length == 2 && keys[0] == k1 && keys[1] == k2),
                Arg.Any<CommandFlags>()
            );
        await db.Received(1).KeyDeleteAsync(k3, Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task RedisCacheService_DirectKeyOperations_QualifyWithDefaultAppInstanceName()
    {
        var distributedCache = Substitute.For<IDistributedCache>();
        var mux = Substitute.For<IConnectionMultiplexer>();
        var db = Substitute.For<IDatabase>();
        mux.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(db);
        db.StringSetAsync(
                Arg.Is<RedisKey>(k => k == "app:idemp:req-1"),
                Arg.Any<RedisValue>(),
                Arg.Any<TimeSpan?>(),
                When.NotExists
            )
            .Returns(true);
        db.StringGetAsync(Arg.Is<RedisKey>(k => k == "app:nav:stamp"), Arg.Any<CommandFlags>())
            .Returns((RedisValue)"42");
        db.ScriptEvaluateAsync(
                Arg.Any<string>(),
                Arg.Is<RedisKey[]?>(keys =>
                    keys != null && keys.Length == 1 && keys[0] == "app:nav:stamp"
                ),
                Arg.Any<RedisValue[]?>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(RedisResult.Create(99L));

        var service = new RedisCacheService(
            distributedCache,
            mux,
            NullLogger<RedisCacheService>.Instance
        );

        var added = await service.TryAddAsync("idemp:req-1", "claimed", TimeSpan.FromMinutes(5));
        var current = await service.GetLongAsync("nav:stamp");
        var updated = await service.SetMaxAsync("nav:stamp", 99L, TimeSpan.FromMinutes(5));

        added.Should().BeTrue();
        current.Should().Be(42L);
        updated.Should().Be(99L);
    }

    [Fact]
    public async Task CachingBehavior_SkipsInvalidationOnFailedOrReplayedResult_AndInvalidatesOnSuccess()
    {
        var cache = Substitute.For<ICacheService>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.TenantId.Returns(Guid.NewGuid());

        var resultBehavior = new CachingBehavior<SampleInvalidatingCommand, Result>(
            cache,
            currentUser,
            NullLogger<CachingBehavior<SampleInvalidatingCommand, Result>>.Instance
        );

        var failed = await resultBehavior.Handle(
            new SampleInvalidatingCommand(),
            () =>
                Task.FromResult(
                    Result.Failure(Error.Validation(ErrorCodes.ValidationFailed, "bad"))
                ),
            CancellationToken.None
        );
        failed.IsFailure.Should().BeTrue();
        await cache
            .DidNotReceive()
            .RemoveByPrefixAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());

        var replayed = await resultBehavior.Handle(
            new SampleInvalidatingCommand(),
            () => Task.FromResult(Result.Replay()),
            CancellationToken.None
        );
        replayed.IsReplay().Should().BeTrue();
        await cache
            .DidNotReceive()
            .RemoveByPrefixAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());

        var typedBehavior = new CachingBehavior<SampleTypedInvalidatingCommand, Result<bool>>(
            cache,
            currentUser,
            NullLogger<CachingBehavior<SampleTypedInvalidatingCommand, Result<bool>>>.Instance
        );

        var typedFailure = await typedBehavior.Handle(
            new SampleTypedInvalidatingCommand(),
            () =>
                Task.FromResult(
                    Result.Failure<bool>(Error.Forbidden(ErrorCodes.Forbidden, "denied"))
                ),
            CancellationToken.None
        );
        typedFailure.IsFailure.Should().BeTrue();
        await cache
            .DidNotReceive()
            .RemoveByPrefixAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());

        var succeeded = await typedBehavior.Handle(
            new SampleTypedInvalidatingCommand(),
            () => Task.FromResult(Result.Success(true)),
            CancellationToken.None
        );
        succeeded.IsSuccess.Should().BeTrue();
        await cache.Received(1).RemoveByPrefixAsync("Roles:", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CachingBehavior_DoesNotCacheFailedResults_AndBumpsGlobalNavStampForUserGroupMutations()
    {
        var cache = Substitute.For<ICacheService>();
        var navStamp = Substitute.For<INavigationCacheStampService>();
        var sp = Substitute.For<IServiceProvider>();
        sp.GetService(typeof(INavigationCacheStampService)).Returns(navStamp);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        currentUser.IncludeChildTenants.Returns(false);
        currentUser.Permissions.Returns(Array.Empty<string>());

        var queryBehavior = new CachingBehavior<SampleCachedQuery, Result<string>>(
            cache,
            currentUser,
            NullLogger<CachingBehavior<SampleCachedQuery, Result<string>>>.Instance,
            sp
        );

        var failed = await queryBehavior.Handle(
            new SampleCachedQuery(),
            () =>
                Task.FromResult(
                    Result.Failure<string>(Error.NotFound(ErrorCodes.NotFound, "miss"))
                ),
            CancellationToken.None
        );
        failed.IsFailure.Should().BeTrue();
        await cache
            .DidNotReceive()
            .SetAsync(
                Arg.Any<string>(),
                Arg.Any<object>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            );

        var navBehavior = new CachingBehavior<SampleUserGroupNavInvalidatingCommand, Result>(
            cache,
            currentUser,
            NullLogger<CachingBehavior<SampleUserGroupNavInvalidatingCommand, Result>>.Instance,
            sp
        );
        var mutated = await navBehavior.Handle(
            new SampleUserGroupNavInvalidatingCommand(),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );
        mutated.IsSuccess.Should().BeTrue();
        await navStamp.Received(1).BumpGlobalAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("en.json")]
    [InlineData("ar.json")]
    public void SharedLocalizationResources_ContainAllSudoValidationKeys(string fileName)
    {
        var resourcesDir = Path.GetFullPath(
            Path.Combine(
                AppContext.BaseDirectory,
                "..",
                "..",
                "..",
                "..",
                "..",
                "src",
                "Core",
                "Core.Application",
                "Resources",
                "shared"
            )
        );
        var path = Path.Combine(resourcesDir, fileName);
        File.Exists(path).Should().BeTrue($"Expected shared localization file at {path}");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        doc.RootElement.TryGetProperty("sudo", out var sudoSection).Should().BeTrue();

        string[] expectedKeys =
        [
            "required",
            "sessionClaimRequired",
            "tokenInvalid",
            "expired",
            "sessionMismatch",
            "revokedOrExpired",
        ];

        foreach (var key in expectedKeys)
        {
            sudoSection
                .TryGetProperty(key, out var val)
                .Should()
                .BeTrue($"Missing sudo.{key} in {fileName}");
            string.IsNullOrWhiteSpace(val.GetString())
                .Should()
                .BeFalse($"Blank sudo.{key} in {fileName}");
        }
    }

    [IdempotencyExempt("Unit test read-only gateway probe")]
    private sealed record SampleExemptCommand : ICommand<string>;

    [Fact]
    public void TenantCacheScope_TreatsIntegrationsAsGlobalCatalogPrefix()
    {
        var tenantId = Guid.NewGuid();
        TenantCacheScope.IsGlobalCatalogPrefix("Integrations:42").Should().BeTrue();
        TenantCacheScope
            .BuildScopedPrefix(tenantId, "Integrations:42")
            .Should()
            .Be("Integrations:42");
    }

    [Fact]
    public async Task RedisCacheService_RemoveByPrefixAsync_ThrowsWhenAnyPrimaryIsDisconnected()
    {
        var distributedCache = Substitute.For<IDistributedCache>();
        var mux = Substitute.For<IConnectionMultiplexer>();
        var primaryA = Substitute.For<IServer>();
        var primaryB = Substitute.For<IServer>();
        var db = Substitute.For<IDatabase>();
        var epA = new DnsEndPoint("node-a", 6379);
        var epB = new DnsEndPoint("node-b", 6379);

        primaryA.IsConnected.Returns(false);
        primaryA.EndPoint.Returns(epA);
        primaryB.IsConnected.Returns(true);
        primaryB.EndPoint.Returns(epB);

        mux.GetEndPoints(Arg.Any<bool>()).Returns([epA, epB]);
        mux.GetServer(epA, Arg.Any<object?>()).Returns(primaryA);
        mux.GetServer(epB, Arg.Any<object?>()).Returns(primaryB);
        mux.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(db);
        primaryB
            .KeysAsync(
                Arg.Any<int>(),
                Arg.Any<RedisValue>(),
                Arg.Any<int>(),
                Arg.Any<long>(),
                Arg.Any<int>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(ToAsyncEnumerable([]));

        var service = new RedisCacheService(
            distributedCache,
            mux,
            NullLogger<RedisCacheService>.Instance,
            MsOptions.Create(new CacheSettings { InstanceName = "scripe:" })
        );

        var act = () => service.RemoveByPrefixAsync("Roles:", CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task IdempotencyBehavior_SkipsReceiptPersistenceForIdempotencyExemptCommands()
    {
        var sp = Substitute.For<IServiceProvider>();
        var context = Substitute.For<IIdempotencyContext>();
        context.IdempotencyKey.Returns("client-retry-key-123");
        sp.GetService(typeof(IIdempotencyContext)).Returns(context);

        var behavior = new IdempotencyBehavior<SampleExemptCommand, Result<string>>(
            sp,
            NullLogger<IdempotencyBehavior<SampleExemptCommand, Result<string>>>.Instance
        );

        var calls = 0;
        var res = await behavior.Handle(
            new SampleExemptCommand(),
            () =>
            {
                calls++;
                return Task.FromResult(Result.Success("live-probe"));
            },
            CancellationToken.None
        );

        calls.Should().Be(1);
        res.IsSuccess.Should().BeTrue();
        res.Value.Should().Be("live-probe");
        sp.DidNotReceive().GetService(typeof(IModuleDbContextResolver));
    }
}
