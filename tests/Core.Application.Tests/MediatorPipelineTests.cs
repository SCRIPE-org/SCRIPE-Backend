
using AstraFlow.Mediator;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Tests;

/// <summary>
/// Tests for SCRIPE's AstraFlow pipeline extensions:
/// pre-processors, post-processors, and notification publish strategy.
///
/// These are SCRIPE feature tests that verify the mediator pipeline behaves
/// correctly for SCRIPE request types — not framework version smoke tests.
/// </summary>
public sealed class MediatorPipelineTests
{
    // ─── Pre-Processor ────────────────────────────────────────────────────────

    [Fact]
    public async Task PreProcessor_RunsBeforeHandler()
    {
        var log = new PipelineLog();
        var services = new ServiceCollection();
        services.AddSingleton(log);
        // OrderedRequest handler is auto-discovered in this assembly.
        services.AddAstraFlowMediator(typeof(MediatorPipelineTests));
        services.AddScoped<IRequestPreProcessor<OrderedRequest>, LoggingPreProcessor>();

        await using var provider = services.BuildServiceProvider();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(new OrderedRequest());

        result.Should().Be("handler");
        log.Items.Should().Equal("pre-processor", "handler");
    }

    // ─── Post-Processor ───────────────────────────────────────────────────────

    [Fact]
    public async Task PostProcessor_RunsAfterHandler()
    {
        var log = new PipelineLog();
        var services = new ServiceCollection();
        services.AddSingleton(log);
        // OrderedRequest handler is auto-discovered in this assembly.
        services.AddAstraFlowMediator(typeof(MediatorPipelineTests));
        services.AddScoped<IRequestPostProcessor<OrderedRequest, string>, LoggingPostProcessor>();

        await using var provider = services.BuildServiceProvider();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(new OrderedRequest());

        result.Should().Be("handler");
        log.Items.Should().Equal("handler", "post-processor");
    }

    // ─── Bounded-Parallel Notification Dispatch ───────────────────────────────

    [Fact]
    public async Task BoundedParallelNotification_AllHandlersRun()
    {
        var log = new PipelineLog();
        var services = new ServiceCollection();
        services.AddSingleton(log);
        services.Configure<NotificationPublishOptions>(opts =>
        {
            opts.PublishStrategy = NotificationPublishStrategy.BoundedParallel;
            opts.MaxDegreeOfParallelism = 2;
            opts.FailurePolicy = NotificationFailurePolicy.Continue;
        });
        services.AddAstraFlowMediator(typeof(MediatorPipelineTests));

        await using var provider = services.BuildServiceProvider();
        var publisher = provider.GetRequiredService<IPublisher>();

        await publisher.Publish(new ParallelTestNotification());

        // Both handlers must have run; order may differ due to parallelism.
        log.Items.Should().Contain("parallel:one");
        log.Items.Should().Contain("parallel:two");
    }

    // ─── Shared test types ────────────────────────────────────────────────────

    public sealed class PipelineLog
    {
        public List<string> Items { get; } = [];
    }

    public sealed record OrderedRequest : IRequest<string>;
    public sealed record ParallelTestNotification : INotification;

    public sealed class OrderedRequestHandler(PipelineLog log)
        : IRequestHandler<OrderedRequest, string>
    {
        public Task<string> Handle(OrderedRequest request, CancellationToken ct)
        {
            log.Items.Add("handler");
            return Task.FromResult("handler");
        }
    }

    public sealed class LoggingPreProcessor(PipelineLog log)
        : IRequestPreProcessor<OrderedRequest>
    {
        public Task Process(OrderedRequest request, CancellationToken ct)
        {
            log.Items.Add("pre-processor");
            return Task.CompletedTask;
        }
    }

    public sealed class LoggingPostProcessor(PipelineLog log)
        : IRequestPostProcessor<OrderedRequest, string>
    {
        public Task Process(OrderedRequest request, string response, CancellationToken ct)
        {
            log.Items.Add("post-processor");
            return Task.CompletedTask;
        }
    }

    public sealed class ParallelFirstHandler(PipelineLog log)
        : INotificationHandler<ParallelTestNotification>
    {
        public Task Handle(ParallelTestNotification notification, CancellationToken ct)
        {
            log.Items.Add("parallel:one");
            return Task.CompletedTask;
        }
    }

    public sealed class ParallelSecondHandler(PipelineLog log)
        : INotificationHandler<ParallelTestNotification>
    {
        public Task Handle(ParallelTestNotification notification, CancellationToken ct)
        {
            log.Items.Add("parallel:two");
            return Task.CompletedTask;
        }
    }
}
