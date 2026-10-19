using Core.Application.Common;
using Core.Application.Idempotency;
using AwesomeAssertions;

namespace Core.Application.Tests.Idempotency;

/// <summary>Protects the Core in-memory key namespace from operation/key delimiter collisions.</summary>
public sealed class InMemoryIdempotencyStoreTests
{
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task ExecuteAsync_DistinguishesOperationAndKeySegmentsContainingDelimiter()
    {
        var tenantId = Guid.NewGuid();
        var firstKey = IdempotencyKey.Create(tenantId, "finance:record", "payment").Value;
        var secondKey = IdempotencyKey.Create(tenantId, "finance", "record:payment").Value;
        var store = new InMemoryIdempotencyStore();
        var operationCalls = 0;

        var first = await store.ExecuteAsync(
            firstKey,
            _ =>
            {
                operationCalls++;
                return Task.FromResult(Result.Success("first operation"));
            },
            CancellationToken.None);
        var second = await store.ExecuteAsync(
            secondKey,
            _ =>
            {
                operationCalls++;
                return Task.FromResult(Result.Success("second operation"));
            },
            CancellationToken.None);

        first.Value.Should().Be("first operation");
        second.Value.Should().Be("second operation");
        operationCalls.Should().Be(2);
        firstKey.ToStorageKey().Should().NotBe(secondKey.ToStorageKey());
    }

    [Fact]
    public async Task ExecuteAsync_ScopesTheSameCallerKeyToItsTenant()
    {
        var firstTenantId = Guid.NewGuid();
        var secondTenantId = Guid.NewGuid();
        var firstKey = IdempotencyKey.Create(firstTenantId, "Finance.AllocatePayment", "shared-key").Value;
        var secondKey = IdempotencyKey.Create(secondTenantId, "Finance.AllocatePayment", "shared-key").Value;
        var store = new InMemoryIdempotencyStore();
        var operationCalls = 0;

        var first = await store.ExecuteAsync(
            firstKey,
            _ =>
            {
                operationCalls++;
                return Task.FromResult(Result.Success("first tenant"));
            },
            CancellationToken.None);
        var second = await store.ExecuteAsync(
            secondKey,
            _ =>
            {
                operationCalls++;
                return Task.FromResult(Result.Success("second tenant"));
            },
            CancellationToken.None);

        first.Value.Should().Be("first tenant");
        second.Value.Should().Be("second tenant");
        operationCalls.Should().Be(2);
    }

    [Fact]
    public async Task ExecuteAsync_ConcurrentCallsWithSameIdentityShareOneExecutionAndResult()
    {
        var key = IdempotencyKey.Create(Guid.NewGuid(), "Finance.AllocatePayment", "concurrent-key").Value;
        var store = new InMemoryIdempotencyStore();
        var operationStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseOperation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var operationCalls = 0;

        async Task<Result<string>> Operation(CancellationToken ct)
        {
            Interlocked.Increment(ref operationCalls);
            operationStarted.TrySetResult();
            await releaseOperation.Task.WaitAsync(ct);
            return Result.Success("shared result");
        }

        var firstCall = store.ExecuteAsync(key, Operation, CancellationToken.None);
        await operationStarted.Task.WaitAsync(OperationTimeout);
        var secondCall = store.ExecuteAsync(key, Operation, CancellationToken.None);
        operationCalls.Should().Be(1);

        releaseOperation.TrySetResult();
        var results = await Task.WhenAll(firstCall, secondCall);

        results.Select(result => result.Value).Should().OnlyContain(value => value == "shared result");
        operationCalls.Should().Be(1);
    }
}
