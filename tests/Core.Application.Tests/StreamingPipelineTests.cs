using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Tests;

/// <summary>
/// Tests for SCRIPE's streaming pipeline.
///
/// Verifies that IStreamRequest handlers yield items correctly and that
/// IStreamPipelineBehavior wrappers execute around the stream handler.
/// These test the streaming contracts used by SCRIPE's audit-log streaming
/// endpoint and any future streaming queries.
/// </summary>
public sealed class StreamingPipelineTests
{
    // ─── Basic stream yields all items ────────────────────────────────────────

    [Fact]
    public async Task StreamRequest_YieldsAllItems()
    {
        var services = new ServiceCollection();
        // CountingStreamHandler is auto-discovered in this assembly.
        services.AddAstraFlowMediator(typeof(StreamingPipelineTests));

        await using var provider = services.BuildServiceProvider();
        var streamSender = provider.GetRequiredService<IStreamSender>();

        var items = new List<int>();
        await foreach (var item in streamSender.CreateStream(new CountToFiveStream()))
            items.Add(item);

        items.Should().Equal(1, 2, 3, 4, 5);
    }

    // ─── Stream pipeline behavior wraps the handler ───────────────────────────

    [Fact]
    public async Task StreamPipelineBehavior_WrapsStreamHandler()
    {
        var log = new StreamLog();
        var services = new ServiceCollection();
        services.AddSingleton(log);
        // CountingStreamHandler is auto-discovered; behaviors must be registered explicitly.
        services.AddAstraFlowMediator(typeof(StreamingPipelineTests));
        services.AddScoped<
            IStreamPipelineBehavior<CountToFiveStream, int>,
            CountingStreamBehavior
        >();

        await using var provider = services.BuildServiceProvider();
        var streamSender = provider.GetRequiredService<IStreamSender>();

        var items = new List<int>();
        await foreach (var item in streamSender.CreateStream(new CountToFiveStream()))
            items.Add(item);

        items.Should().Equal(1, 2, 3, 4, 5);
        log.Items.Should().Contain("stream-complete:5");
    }

    // ─── Shared test types ────────────────────────────────────────────────────

    public sealed class StreamLog
    {
        public List<string> Items { get; } = [];
    }

    public sealed record CountToFiveStream : IStreamRequest<int>;

    public sealed class CountingStreamHandler : IStreamRequestHandler<CountToFiveStream, int>
    {
        public async IAsyncEnumerable<int> Handle(
            CountToFiveStream request,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct
        )
        {
            for (var i = 1; i <= 5; i++)
            {
                yield return i;
                await Task.Yield();
            }
        }
    }

    public sealed class CountingStreamBehavior(StreamLog log)
        : IStreamPipelineBehavior<CountToFiveStream, int>
    {
        public async IAsyncEnumerable<int> Handle(
            CountToFiveStream request,
            StreamHandlerDelegate<int> next,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct
        )
        {
            var count = 0;
            await foreach (var item in next().WithCancellation(ct))
            {
                count++;
                yield return item;
            }
            log.Items.Add($"stream-complete:{count}");
        }
    }
}
