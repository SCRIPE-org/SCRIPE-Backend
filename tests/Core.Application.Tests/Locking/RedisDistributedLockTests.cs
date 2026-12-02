using Core.Infrastructure.Locking;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using StackExchange.Redis;

namespace Core.Application.Tests.Locking;

public sealed class RedisDistributedLockTests
{
    [Fact]
    public async Task TryAcquire_does_not_call_redis_when_already_cancelled()
    {
        var (redis, database) = CreateRedis();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var distributedLock = new RedisDistributedLock(
            redis,
            NullLogger<RedisDistributedLock>.Instance
        );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            distributedLock.TryAcquireAsync(
                "test:resource",
                TimeSpan.FromMinutes(1),
                cancellation.Token
            )
        );

        await database
            .DidNotReceive()
            .LockTakeAsync(
                Arg.Any<RedisKey>(),
                Arg.Any<RedisValue>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CommandFlags>()
            );
    }

    [Fact]
    public async Task Acquire_releases_lease_if_cancelled_while_redis_request_is_pending()
    {
        var (redis, database) = CreateRedis();
        var requestStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var lockResult = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        database
            .LockTakeAsync(
                Arg.Any<RedisKey>(),
                Arg.Any<RedisValue>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(_ =>
            {
                requestStarted.TrySetResult();
                return lockResult.Task;
            });
        database
            .LockReleaseAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>())
            .Returns(Task.FromResult(true));

        var distributedLock = new RedisDistributedLock(
            redis,
            NullLogger<RedisDistributedLock>.Instance
        );
        using var cancellation = new CancellationTokenSource();
        var acquisition = distributedLock.AcquireAsync(
            "test:resource",
            TimeSpan.FromMinutes(1),
            TimeSpan.FromSeconds(5),
            cancellation.Token
        );

        await requestStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();
        lockResult.SetResult(true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => acquisition);
        await database
            .Received(1)
            .LockReleaseAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task TryAcquire_propagates_cancellation_if_pending_redis_request_fails_to_acquire()
    {
        var (redis, database) = CreateRedis();
        var requestStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var lockResult = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        database
            .LockTakeAsync(
                Arg.Any<RedisKey>(),
                Arg.Any<RedisValue>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(_ =>
            {
                requestStarted.TrySetResult();
                return lockResult.Task;
            });

        var distributedLock = new RedisDistributedLock(
            redis,
            NullLogger<RedisDistributedLock>.Instance
        );
        using var cancellation = new CancellationTokenSource();
        var acquisition = distributedLock.TryAcquireAsync(
            "test:resource",
            TimeSpan.FromMinutes(1),
            cancellation.Token
        );

        await requestStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();
        lockResult.SetResult(false);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => acquisition);
        await database
            .DidNotReceive()
            .LockReleaseAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>());
        redis.Received(1).GetDatabase(Arg.Any<int>(), Arg.Any<object?>());
    }

    [Fact]
    public async Task Acquire_discards_lease_returned_after_wait_timeout()
    {
        var (redis, database) = CreateRedis();
        var requestStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var lockResult = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        database
            .LockTakeAsync(
                Arg.Any<RedisKey>(),
                Arg.Any<RedisValue>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(_ =>
            {
                requestStarted.TrySetResult();
                return lockResult.Task;
            });
        database
            .LockReleaseAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>())
            .Returns(Task.FromResult(true));

        var distributedLock = new RedisDistributedLock(
            redis,
            NullLogger<RedisDistributedLock>.Instance
        );
        var acquisition = distributedLock.AcquireAsync(
            "test:resource",
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMilliseconds(50)
        );

        await requestStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(TimeSpan.FromMilliseconds(100));
        lockResult.SetResult(true);

        await Assert.ThrowsAsync<TimeoutException>(() => acquisition);
        await database
            .Received(1)
            .LockReleaseAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>());
    }

    private static (IConnectionMultiplexer Redis, IDatabase Database) CreateRedis()
    {
        var redis = Substitute.For<IConnectionMultiplexer>();
        var database = Substitute.For<IDatabase>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(database);
        return (redis, database);
    }
}
