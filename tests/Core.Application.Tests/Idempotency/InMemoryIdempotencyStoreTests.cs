using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using AwesomeAssertions;
using Xunit;

namespace Core.Application.Tests.Idempotency;

public sealed class InMemoryIdempotencyStoreTests
{
    private static IdempotencyKey Key(Guid tenantId, string operationName, string key) =>
        IdempotencyKey.Create(tenantId, operationName, key).Value;

    [Fact]
    public async Task ExecuteAsync_FirstCall_RunsOperationAndReturnsItsResult()
    {
        var store = new InMemoryIdempotencyStore();
        var key = Key(Guid.NewGuid(), "Booking.CreateHold", "token-1");
        var callCount = 0;

        var result = await store.ExecuteAsync(key, ct =>
        {
            callCount++;
            return Task.FromResult(Result.Success("hold-1"));
        }, CancellationToken.None);

        callCount.Should().Be(1);
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("hold-1");
    }

    [Fact]
    public async Task ExecuteAsync_RepeatCallWithSameKey_ReplaysStoredResultWithoutReexecuting()
    {
        var store = new InMemoryIdempotencyStore();
        var key = Key(Guid.NewGuid(), "Booking.CreateHold", "token-1");
        var callCount = 0;

        Task<Result<string>> Operation(CancellationToken ct)
        {
            callCount++;
            return Task.FromResult(Result.Success($"hold-{callCount}"));
        }

        var first = await store.ExecuteAsync(key, Operation, CancellationToken.None);
        var second = await store.ExecuteAsync(key, Operation, CancellationToken.None);

        callCount.Should().Be(1);
        second.Value.Should().Be(first.Value);
        second.Value.Should().Be("hold-1");
    }

    [Fact]
    public async Task ExecuteAsync_DifferentOperationName_IsNotTreatedAsADuplicate()
    {
        var store = new InMemoryIdempotencyStore();
        var tenantId = Guid.NewGuid();
        var callCount = 0;

        Task<Result<string>> Operation(CancellationToken ct)
        {
            callCount++;
            return Task.FromResult(Result.Success("x"));
        }

        await store.ExecuteAsync(Key(tenantId, "Booking.CreateHold", "token-1"), Operation, CancellationToken.None);
        await store.ExecuteAsync(Key(tenantId, "Booking.ConfirmReservation", "token-1"), Operation, CancellationToken.None);

        callCount.Should().Be(2, "the same raw key under a different operation identity must not collide");
    }

    [Fact]
    public async Task ExecuteAsync_DifferentTenant_IsNotTreatedAsADuplicate()
    {
        var store = new InMemoryIdempotencyStore();
        var callCount = 0;

        Task<Result<string>> Operation(CancellationToken ct)
        {
            callCount++;
            return Task.FromResult(Result.Success("x"));
        }

        await store.ExecuteAsync(Key(Guid.NewGuid(), "Booking.CreateHold", "token-1"), Operation, CancellationToken.None);
        await store.ExecuteAsync(Key(Guid.NewGuid(), "Booking.CreateHold", "token-1"), Operation, CancellationToken.None);

        callCount.Should().Be(2, "the same raw key under a different tenant must never be treated as a duplicate");
    }

    [Fact]
    public async Task ExecuteAsync_ConcurrentCallsForTheSameKey_ExecuteTheOperationExactlyOnce()
    {
        var store = new InMemoryIdempotencyStore();
        var key = Key(Guid.NewGuid(), "Booking.CreateHold", "token-1");
        var callCount = 0;
        var releaseGate = new TaskCompletionSource();

        async Task<Result<string>> Operation(CancellationToken ct)
        {
            Interlocked.Increment(ref callCount);
            await releaseGate.Task; // hold every racer inside the operation until released
            return Result.Success("hold-1");
        }

        var racers = Enumerable.Range(0, 20)
            .Select(_ => store.ExecuteAsync(key, Operation, CancellationToken.None))
            .ToArray();

        await Task.Delay(50); // let every racer reach and block inside Operation
        releaseGate.SetResult();
        var results = await Task.WhenAll(racers);

        callCount.Should().Be(1, "genuinely concurrent callers for one key must converge on a single execution");
        results.Should().OnlyContain(r => r.IsSuccess && r.Value == "hold-1");
    }

    [Fact]
    public async Task ExecuteAsync_BusinessFailureResult_IsCachedAndReplayed()
    {
        var store = new InMemoryIdempotencyStore();
        var key = Key(Guid.NewGuid(), "Booking.CreateHold", "token-1");
        var callCount = 0;

        Task<Result<string>> Operation(CancellationToken ct)
        {
            callCount++;
            return Task.FromResult(Result.Failure<string>(Error.Conflict(ErrorCodes.AlreadyExists, "already exists")));
        }

        var first = await store.ExecuteAsync(key, Operation, CancellationToken.None);
        var second = await store.ExecuteAsync(key, Operation, CancellationToken.None);

        callCount.Should().Be(1, "a deterministic business-failure outcome is a valid result to replay");
        second.IsSuccess.Should().BeFalse();
        second.Error.Should().Be(first.Error);
    }

    [Fact]
    public async Task ExecuteAsync_ThrownException_IsNotCached_AndAllowsARetryToSucceed()
    {
        var store = new InMemoryIdempotencyStore();
        var key = Key(Guid.NewGuid(), "Booking.CreateHold", "token-1");
        var attempt = 0;

        Task<Result<string>> FlakyOperation(CancellationToken ct)
        {
            attempt++;
            if (attempt == 1)
            {
                throw new InvalidOperationException("transient fault");
            }

            return Task.FromResult(Result.Success("hold-1"));
        }

        var act = async () => await store.ExecuteAsync(key, FlakyOperation, CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>();

        var retried = await store.ExecuteAsync(key, FlakyOperation, CancellationToken.None);

        attempt.Should().Be(2, "a thrown fault must not be cached — the next call is a fresh attempt");
        retried.IsSuccess.Should().BeTrue();
        retried.Value.Should().Be("hold-1");
    }

    [Fact]
    public async Task ExecuteAsync_SameKeyWithADifferentResultShape_ThrowsInsteadOfReturningTheWrongType()
    {
        var store = new InMemoryIdempotencyStore();
        var key = Key(Guid.NewGuid(), "Booking.CreateHold", "token-1");

        await store.ExecuteAsync(key, _ => Task.FromResult(Result.Success("hold-1")), CancellationToken.None);

        var act = async () => await store.ExecuteAsync(key, _ => Task.FromResult(Result.Success(42)), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
