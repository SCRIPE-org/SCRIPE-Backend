using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Locking;
using Core.Infrastructure.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace API.IntegrationTests.BackgroundJobs;

public sealed class OutboxProcessorConcurrencyTests
{
    [Fact]
    public async Task Concurrent_direct_scheduler_invocation_skips_while_dispatch_lock_is_held()
    {
        var scopeFactory = new BlockingScopeFactory();
        var processor = new OutboxProcessorJob(
            scopeFactory,
            new OutboxContextRegistry([new OutboxContextRegistration(typeof(string))]),
            new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance),
            NullLogger<OutboxProcessorJob>.Instance
        );

        var firstRun = Task.Run(() => processor.ExecuteAsync());
        await scopeFactory.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await processor.ExecuteAsync();
        Assert.Equal(1, scopeFactory.CreateScopeCount);

        scopeFactory.Release.TrySetResult();
        await firstRun.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, scopeFactory.CreateScopeCount);
    }

    private sealed class BlockingScopeFactory : IServiceScopeFactory
    {
        private int _createScopeCount;

        public TaskCompletionSource Entered { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int CreateScopeCount => Volatile.Read(ref _createScopeCount);

        public IServiceScope CreateScope()
        {
            Interlocked.Increment(ref _createScopeCount);
            Entered.TrySetResult();
            Release.Task.GetAwaiter().GetResult();
            throw new InvalidOperationException("Synthetic scope-resolution barrier released.");
        }
    }
}
