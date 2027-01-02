using System.Collections.Concurrent;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Locking;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Core.Application.Tests.Outbox;

public sealed class NativeOutboxAndInboxContractTests
{
    private static readonly JsonSerializerOptions OutboxJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    [Fact]
    public async Task OutboxProcessorPerContextLockIsolatesDistinctContexts()
    {
        var dbName = $"outbox-lock-{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddSingleton(new DatabaseOptions());
        services.AddDbContext<CoreDbContext>(opts => opts.UseInMemoryDatabase(dbName));
        services.AddDbContext<SecondaryOutboxDbContext>(opts => opts.UseInMemoryDatabase(dbName));

        var published = new ConcurrentBag<Guid>();
        var publisher = Substitute.For<IDomainEventPublisher>();
        publisher
            .PublishAsync(Arg.Any<SampleContractDomainEvent>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                published.Add(ci.Arg<SampleContractDomainEvent>().MarkerId);
                return Task.CompletedTask;
            });
        services.AddScoped(_ => publisher);

        await using var provider = services.BuildServiceProvider();
        var markerId = Guid.NewGuid();

        await using (var seedScope = provider.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<SecondaryOutboxDbContext>();
            var domainEvent = new SampleContractDomainEvent(markerId);
            db.OutboxMessages.Add(
                new OutboxMessage
                {
                    Id = Guid.NewGuid(),
                    Type = typeof(SampleContractDomainEvent).AssemblyQualifiedName!,
                    Content = JsonSerializer.Serialize(domainEvent, OutboxJsonOptions),
                    OccurredOn = DateTime.UtcNow,
                }
            );
            await db.SaveChangesAsync();
        }

        // Hold CoreDbContext's per-context lock externally; SecondaryOutboxDbContext must still drain.
        var distributedLock = new InMemoryDistributedLock(
            NullLogger<InMemoryDistributedLock>.Instance
        );
        await using var heldCoreLock = await distributedLock.TryAcquireAsync(
            $"job:outbox-processor:dispatch-lock:{nameof(CoreDbContext)}",
            TimeSpan.FromMinutes(1)
        );
        heldCoreLock.Should().NotBeNull();

        var processor = new OutboxProcessorJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new OutboxContextRegistry([
                new OutboxContextRegistration(typeof(CoreDbContext)),
                new OutboxContextRegistration(typeof(SecondaryOutboxDbContext)),
            ]),
            distributedLock,
            NullLogger<OutboxProcessorJob>.Instance
        );

        await processor.ExecuteAsync();

        published.Should().ContainSingle(id => id == markerId);
    }

    [Fact]
    public async Task OutboxProcessorCheckpointsPerMessageSoMidBatchFailuresDoNotRequeueSucceededMessages()
    {
        var dbName = $"outbox-ckpt-{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddSingleton(new DatabaseOptions());
        services.AddDbContext<CoreDbContext>(opts => opts.UseInMemoryDatabase(dbName));

        var firstMarker = Guid.NewGuid();
        var secondMarker = Guid.NewGuid();
        var thirdMarker = Guid.NewGuid();

        var failSecond = true;
        var deliveryCounts = new ConcurrentDictionary<Guid, int>();
        var publisher = Substitute.For<IDomainEventPublisher>();
        publisher
            .PublishAsync(Arg.Any<SampleContractDomainEvent>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var evt = ci.Arg<SampleContractDomainEvent>();
                deliveryCounts.AddOrUpdate(evt.MarkerId, 1, (_, existing) => existing + 1);
                if (evt.MarkerId == secondMarker && failSecond)
                {
                    throw new TimeoutException("Simulated downstream timeout on msg #2");
                }

                return Task.CompletedTask;
            });
        services.AddScoped(_ => publisher);

        await using var provider = services.BuildServiceProvider();

        var msg1Id = Guid.NewGuid();
        var msg2Id = Guid.NewGuid();
        var msg3Id = Guid.NewGuid();
        var baseUtc = new DateTime(2026, 12, 31, 10, 0, 0, DateTimeKind.Utc);

        await using (var seedScope = provider.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<CoreDbContext>();
            db.OutboxMessages.AddRange(
                CreateDomainOutboxMessage(msg1Id, firstMarker, baseUtc),
                CreateDomainOutboxMessage(msg2Id, secondMarker, baseUtc.AddMilliseconds(10)),
                CreateDomainOutboxMessage(msg3Id, thirdMarker, baseUtc.AddMilliseconds(20))
            );
            await db.SaveChangesAsync();
        }

        var processor = new OutboxProcessorJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new OutboxContextRegistry([new OutboxContextRegistration(typeof(CoreDbContext))]),
            new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance),
            NullLogger<OutboxProcessorJob>.Instance
        );

        await processor.ExecuteAsync();

        await using (var verifyScope = provider.CreateAsyncScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<CoreDbContext>();
            var msg1 = await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == msg1Id);
            var msg2 = await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == msg2Id);
            var msg3 = await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == msg3Id);

            msg1.ProcessedOn.Should().NotBeNull();
            msg3.ProcessedOn.Should().NotBeNull();
            msg2.ProcessedOn.Should().BeNull();
            msg2.RetryCount.Should().Be(1);
            msg2.Error.Should().Be("TimeoutException");
        }

        // Recover msg #2 on next tick: #1 and #3 must NOT be delivered again.
        failSecond = false;
        await processor.ExecuteAsync();

        deliveryCounts[firstMarker].Should().Be(1);
        deliveryCounts[secondMarker].Should().Be(2);
        deliveryCounts[thirdMarker].Should().Be(1);

        await using var finalScope = provider.CreateAsyncScope();
        var finalDb = finalScope.ServiceProvider.GetRequiredService<CoreDbContext>();
        var finalMsg2 = await finalDb.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == msg2Id);
        finalMsg2.ProcessedOn.Should().NotBeNull();
    }

    [Theory]
    [InlineData("System.Diagnostics.Process, System.Diagnostics.Process")]
    [InlineData("System.Collections.Generic.List`1[[System.String, mscorlib]], mscorlib")]
    [InlineData("Core.Application.DTOs.WebhookSubscriptionResponse, Core.Application")]
    [InlineData("Evil.Untrusted.FakeEvent, NonExistentAssembly")]
    public async Task OutboxAllowlistRejectsNonEventAndUntrustedTypesBeforeDeserialization(
        string unsafeTypeName
    )
    {
        var allowlist = new OutboxEventTypeAllowlist();
        allowlist.TryResolveAllowedType(unsafeTypeName, out _).Should().BeFalse();

        var dbName = $"outbox-allow-{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddSingleton(new DatabaseOptions());
        services.AddDbContext<CoreDbContext>(opts => opts.UseInMemoryDatabase(dbName));

        var publisher = Substitute.For<IDomainEventPublisher>();
        var eventBus = Substitute.For<IEventBus>();
        services.AddScoped(_ => publisher);
        services.AddScoped(_ => eventBus);

        await using var provider = services.BuildServiceProvider();
        var msgId = Guid.NewGuid();

        await using (var seedScope = provider.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<CoreDbContext>();
            db.OutboxMessages.Add(
                new OutboxMessage
                {
                    Id = msgId,
                    Type = unsafeTypeName,
                    Content = "{\"fileName\":\"calc.exe\"}",
                    OccurredOn = DateTime.UtcNow,
                }
            );
            await db.SaveChangesAsync();
        }

        var processor = new OutboxProcessorJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new OutboxContextRegistry([new OutboxContextRegistration(typeof(CoreDbContext))]),
            new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance),
            NullLogger<OutboxProcessorJob>.Instance,
            allowlist
        );

        await processor.ExecuteAsync();

        await using var verifyScope = provider.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<CoreDbContext>();
        var row = await verifyDb.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == msgId);
        row.ProcessedOn.Should().BeNull();
        row.RetryCount.Should().Be(5);
        row.Error.Should().Be("DisallowedOrUnknownEventType");

        await publisher
            .DidNotReceiveWithAnyArgs()
            .PublishAsync(Arg.Any<SampleContractDomainEvent>(), Arg.Any<CancellationToken>());
        await eventBus
            .DidNotReceiveWithAnyArgs()
            .PublishAsync(Arg.Any<IIntegrationEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OutboxRetryScheduleTrackerAppliesBoundedExponentialBackoffAcrossTicks()
    {
        var d1 = OutboxRetryScheduleTracker.ComputeBackoffDelay(
            1,
            TimeSpan.FromSeconds(15),
            TimeSpan.FromMinutes(30)
        );
        var d2 = OutboxRetryScheduleTracker.ComputeBackoffDelay(
            2,
            TimeSpan.FromSeconds(15),
            TimeSpan.FromMinutes(30)
        );
        var d3 = OutboxRetryScheduleTracker.ComputeBackoffDelay(
            3,
            TimeSpan.FromSeconds(15),
            TimeSpan.FromMinutes(30)
        );
        var capped = OutboxRetryScheduleTracker.ComputeBackoffDelay(
            10,
            TimeSpan.FromSeconds(15),
            TimeSpan.FromMinutes(5)
        );

        d1.Should().Be(TimeSpan.FromSeconds(15));
        d2.Should().Be(TimeSpan.FromSeconds(30));
        d3.Should().Be(TimeSpan.FromSeconds(60));
        capped.Should().Be(TimeSpan.FromMinutes(5));

        var dbName = $"outbox-backoff-{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddSingleton(new DatabaseOptions());
        services.AddDbContext<CoreDbContext>(opts => opts.UseInMemoryDatabase(dbName));

        var currentUtc = new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(_ => currentUtc);

        var attempts = 0;
        var shouldFail = true;
        var publisher = Substitute.For<IDomainEventPublisher>();
        publisher
            .PublishAsync(Arg.Any<SampleContractDomainEvent>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                attempts++;
                if (shouldFail)
                {
                    throw new InvalidOperationException("Transient outage");
                }

                return Task.CompletedTask;
            });
        services.AddScoped(_ => publisher);

        await using var provider = services.BuildServiceProvider();
        var msgId = Guid.NewGuid();

        await using (var seedScope = provider.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<CoreDbContext>();
            db.OutboxMessages.Add(CreateDomainOutboxMessage(msgId, Guid.NewGuid(), currentUtc));
            await db.SaveChangesAsync();
        }

        var tracker = new OutboxRetryScheduleTracker(
            baseDelay: TimeSpan.FromSeconds(30),
            maxDelay: TimeSpan.FromMinutes(10),
            maxJitterRatio: 0d
        );
        var processor = new OutboxProcessorJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new OutboxContextRegistry([new OutboxContextRegistration(typeof(CoreDbContext))]),
            new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance),
            NullLogger<OutboxProcessorJob>.Instance,
            new OutboxEventTypeAllowlist(),
            tracker,
            clock
        );

        // Attempt 1 fails -> defers for 30s.
        await processor.ExecuteAsync();
        attempts.Should().Be(1);

        // +10s: still within 30s backoff window -> skipped without calling publisher.
        currentUtc = currentUtc.AddSeconds(10);
        shouldFail = false;
        await processor.ExecuteAsync();
        attempts.Should().Be(1);

        // +25s (total +35s >= 30s): now due -> succeeds.
        currentUtc = currentUtc.AddSeconds(25);
        await processor.ExecuteAsync();
        attempts.Should().Be(2);

        await using var verifyScope = provider.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<CoreDbContext>();
        var finalRow = await verifyDb.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == msgId);
        finalRow.ProcessedOn.Should().NotBeNull();
    }

    [Fact]
    public async Task InboxIdempotencyGuardPreservesMultiSubscriberFanOutWhileDeduplicatingPerHandler()
    {
        var dbName = $"inbox-guard-{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddSingleton(new DatabaseOptions());
        services.AddDbContext<CoreDbContext>(opts => opts.UseInMemoryDatabase(dbName));

        await using var provider = services.BuildServiceProvider();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(new DateTime(2026, 12, 31, 14, 0, 0, DateTimeKind.Utc));
        var guard = new InboxIdempotencyGuard(clock, NullLogger<InboxIdempotencyGuard>.Instance);

        var eventId = Guid.NewGuid();
        var handlerAlphaExecutions = 0;
        var handlerBetaExecutions = 0;

        await using (var s1 = provider.CreateAsyncScope())
        {
            var db = s1.ServiceProvider.GetRequiredService<CoreDbContext>();
            var r1 = await guard.TryExecuteAsync(
                db,
                eventId,
                "webhook-fanout-alpha",
                _ =>
                {
                    handlerAlphaExecutions++;
                    return Task.CompletedTask;
                }
            );
            r1.Should().Be(InboxExecutionOutcome.Processed);
        }

        // Same eventId + DIFFERENT handler must execute cleanly (fan-out preserved).
        await using (var s2 = provider.CreateAsyncScope())
        {
            var db = s2.ServiceProvider.GetRequiredService<CoreDbContext>();
            var r2 = await guard.TryExecuteAsync(
                db,
                eventId,
                "analytics-projection-beta",
                _ =>
                {
                    handlerBetaExecutions++;
                    return Task.CompletedTask;
                }
            );
            r2.Should().Be(InboxExecutionOutcome.Processed);
        }

        // Duplicate redelivery of same (eventId, handler-alpha) must skip cleanly.
        await using (var s3 = provider.CreateAsyncScope())
        {
            var db = s3.ServiceProvider.GetRequiredService<CoreDbContext>();
            var r3 = await guard.TryExecuteAsync(
                db,
                eventId,
                "webhook-fanout-alpha",
                _ =>
                {
                    handlerAlphaExecutions++;
                    return Task.CompletedTask;
                }
            );
            r3.Should().Be(InboxExecutionOutcome.SkippedDuplicate);
        }

        handlerAlphaExecutions.Should().Be(1);
        handlerBetaExecutions.Should().Be(1);

        await using var verifyScope = provider.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<CoreDbContext>();
        var receipts = await verifyDb
            .InboxMessages.AsNoTracking()
            .Where(m => m.EventId == eventId)
            .OrderBy(m => m.HandlerName)
            .ToListAsync();
        receipts.Count.Should().Be(2);
        receipts.Select(r => r.HandlerName).Should().BeEquivalentTo(
            ["analytics-projection-beta", "webhook-fanout-alpha"]
        );
    }

    private static OutboxMessage CreateDomainOutboxMessage(
        Guid messageId,
        Guid markerId,
        DateTime occurredOnUtc
    )
    {
        var domainEvent = new SampleContractDomainEvent(markerId);
        return new OutboxMessage
        {
            Id = messageId,
            Type = typeof(SampleContractDomainEvent).AssemblyQualifiedName!,
            Content = JsonSerializer.Serialize(domainEvent, OutboxJsonOptions),
            OccurredOn = occurredOnUtc,
        };
    }

    public sealed record SampleContractDomainEvent(Guid MarkerId) : DomainEvent;

    private sealed class SecondaryOutboxDbContext(
        DbContextOptions<SecondaryOutboxDbContext> options,
        DatabaseOptions databaseOptions
    ) : BaseDbContext(options, databaseOptions) { }
}
