using System.Net;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Locking;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.EventHandlers;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using TestCommon.Authorization;
using Xunit.Abstractions;

namespace Finance.Application.Tests.Integration;

/// <summary>
/// PostgreSQL-only proof for Finance payment idempotency. This test is opt-in through the
/// explicitly approved scratch database connection and never starts Testcontainers or targets the
/// configured development database.
/// </summary>
[CollectionDefinition("Finance PostgreSQL acceptance", DisableParallelization = true)]
public sealed class FinancePostgreSqlAcceptanceCollection { }

[Collection("Finance PostgreSQL acceptance")]
public sealed class FinancePostgreSqlAcceptanceTests
{
    internal const string ConnectionVariable = "SCRIPE_API_TEST_POSTGRESQL";
    private const string ApprovedDevelopmentHostVariable =
        "SCRIPE_FINANCE_POSTGRESQL_APPROVED_TEST_HOST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_API_TEST";
    private readonly ITestOutputHelper _output;

    public FinancePostgreSqlAcceptanceTests(ITestOutputHelper output) => _output = output;

    [PostgreSqlScratchFact]
    public async Task Finance_list_repositories_handle_maximum_page_without_offset_overflow()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (var seedContext = CreateContext(connectionString, CurrentUser(tenantId)))
            {
                seedContext.CustomerInvoices.Add(
                    new CustomerInvoice
                    {
                        Id = invoiceId,
                        TenantId = tenantId,
                        InvoiceNumber = $"INV-PAGE-{Guid.NewGuid():N}",
                        CustomerContactId = customerId,
                        PayerContactId = payerId,
                        CurrencyCode = "USD",
                        SubtotalAmount = 10m,
                        DiscountAmount = 0m,
                        TaxAmount = 0m,
                        TotalAmount = 10m,
                        IssuedAtUtc = DateTime.UtcNow,
                    }
                );
                seedContext.RecordedPayments.Add(
                    new RecordedPayment
                    {
                        Id = paymentId,
                        TenantId = tenantId,
                        PaymentNumber = $"PAY-PAGE-{Guid.NewGuid():N}",
                        CurrencyCode = "USD",
                        Amount = 10m,
                        AllocatedAmount = 0m,
                        Method = PaymentMethod.Cash,
                        PayerContactId = payerId,
                        RecordedAtUtc = DateTime.UtcNow,
                        RecordedByActorId = actorId,
                        IdempotencyKey = $"pg-page-{Guid.NewGuid():N}",
                    }
                );
                await seedContext.SaveChangesAsync();
            }

            await using var queryContext = CreateContext(connectionString, CurrentUser(tenantId));
            var invoices = await new CustomerInvoiceRepository(queryContext).GetPagedAsync(
                int.MaxValue,
                int.MaxValue,
                payerContactId: payerId
            );
            var payments = await new RecordedPaymentRepository(queryContext).GetPagedAsync(
                int.MaxValue,
                int.MaxValue,
                payerContactId: payerId
            );

            invoices.TotalCount.Should().Be(1);
            invoices.Items.Should().BeEmpty();
            payments.TotalCount.Should().Be(1);
            payments.Items.Should().BeEmpty();
        }
        finally
        {
            await using var cleanupContext = CreateContext(connectionString, CurrentUser(tenantId));
            await cleanupContext
                .CustomerInvoices.IgnoreQueryFilters()
                .Where(invoice => invoice.Id == invoiceId)
                .ExecuteDeleteAsync();
            await cleanupContext
                .RecordedPayments.IgnoreQueryFilters()
                .Where(payment => payment.Id == paymentId)
                .ExecuteDeleteAsync();
        }
    }

    [PostgreSqlScratchFact]
    public async Task MaterializeReceivable_DuplicateOutboxDeliveryCreatesOneInvoiceAndLineSet()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var snapshotId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var payerId = Guid.NewGuid();

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();
        await InitializeOutboxTablesAsync(connectionString, tenantId);

        var @event = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            reservationId,
            snapshotId,
            resourceId,
            profileId,
            customerId,
            payerId
        );
        var eventId = @event.EventId;
        var snapshotReader = Substitute.For<IPriceSnapshotFinanceReader>();
        snapshotReader
            .GetConfirmedDetailAsync(tenantId, snapshotId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ConfirmedPriceSnapshotDetail(
                        new ConfirmedPriceSnapshotSummary(
                            snapshotId,
                            tenantId,
                            reservationId,
                            resourceId,
                            payerId,
                            "USD",
                            108m,
                            IsBound: true
                        ),
                        SubtotalAmount: 100m,
                        DiscountAmount: 0m,
                        TaxAmount: 8m,
                        RoundingAdjustment: 0m,
                        Lines:
                        [
                            new ConfirmedPriceSnapshotLine(
                                Guid.NewGuid(),
                                "Synthetic reservation charge",
                                CommercialSnapshotLineKind.Charge,
                                108m,
                                1
                            ),
                        ]
                    )
                )
            );

        try
        {
            var barrier = new BothSavesBarrier(expectedArrivals: 2);
            var userA = CurrentUser(tenantId);
            var userB = CurrentUser(tenantId);
            await using (var firstDeliveryContext = CreateContext(connectionString, userA, barrier))
            await using (
                var secondDeliveryContext = CreateContext(connectionString, userB, barrier)
            )
            {
                var firstDelivery = BuildMaterializeHandler(firstDeliveryContext, snapshotReader)
                    .Handle(
                        new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(
                            @event
                        ),
                        CancellationToken.None
                    );
                var concurrentDelivery = BuildMaterializeHandler(
                        secondDeliveryContext,
                        snapshotReader
                    )
                    .Handle(
                        new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(
                            @event
                        ),
                        CancellationToken.None
                    );

                await Assert.ThrowsAnyAsync<DbUpdateException>(() =>
                    Task.WhenAll(firstDelivery, concurrentDelivery)
                );
                (firstDelivery.IsCompletedSuccessfully ^ concurrentDelivery.IsCompletedSuccessfully)
                    .Should()
                    .BeTrue();
                (firstDelivery.IsFaulted ^ concurrentDelivery.IsFaulted).Should().BeTrue();
            }

            await using (
                var redeliveryContext = CreateContext(connectionString, CurrentUser(tenantId))
            )
            {
                var handler = BuildMaterializeHandler(redeliveryContext, snapshotReader);
                await handler.Handle(
                    new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(@event),
                    CancellationToken.None
                );
            }

            @event.EventId.Should().Be(eventId);
            await snapshotReader
                .Received(2)
                .GetConfirmedDetailAsync(tenantId, snapshotId, Arg.Any<CancellationToken>());

            await using var verificationContext = CreateContext(
                connectionString,
                CurrentUser(tenantId)
            );
            var invoices = await verificationContext
                .CustomerInvoices.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ToListAsync();
            invoices.Should().ContainSingle();
            invoices[0].TotalAmount.Should().Be(108m);
            invoices[0].PriceSnapshotId.Should().Be(snapshotId);

            var lines = await verificationContext
                .CustomerInvoiceLines.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.InvoiceId == invoices[0].Id)
                .ToListAsync();
            lines.Should().ContainSingle();
            lines[0].TotalAmount.Should().Be(108m);
            var receipts = await verificationContext
                .InboxMessages.AsNoTracking()
                .Where(message =>
                    message.EventId == eventId
                    && message.HandlerName == "finance.reservation-receivable.v1"
                )
                .CountAsync();
            receipts.Should().Be(1);
        }
        finally
        {
            await RemoveReceivableAsync(connectionString, tenantId, reservationId, eventId);
        }
    }

    [PostgreSqlScratchFact]
    public async Task Outbox_retry_after_receiver_commit_redelivers_without_duplicate_invoice()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var snapshotId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var @event = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            reservationId,
            snapshotId,
            resourceId,
            profileId,
            customerId,
            payerId
        );
        var snapshotReader = Substitute.For<IPriceSnapshotFinanceReader>();
        snapshotReader
            .GetConfirmedDetailAsync(tenantId, snapshotId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ConfirmedPriceSnapshotDetail(
                        new ConfirmedPriceSnapshotSummary(
                            snapshotId,
                            tenantId,
                            reservationId,
                            resourceId,
                            payerId,
                            "USD",
                            108m,
                            IsBound: true
                        ),
                        SubtotalAmount: 100m,
                        DiscountAmount: 0m,
                        TaxAmount: 8m,
                        RoundingAdjustment: 0m,
                        Lines:
                        [
                            new ConfirmedPriceSnapshotLine(
                                Guid.NewGuid(),
                                "Synthetic reservation charge",
                                CommercialSnapshotLineKind.Charge,
                                108m,
                                1
                            ),
                        ]
                    )
                )
            );

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        var outboxMessageId = @event.EventId;
        var publishAttempts = 0;
        var services = new ServiceCollection();
        services.AddScoped<PostgreSqlFinanceDbContext>(_ =>
            CreateContext(connectionString, CurrentUser(tenantId))
        );
        services.AddSingleton<IDistributedLock>(
            new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance)
        );
        services.AddScoped<IEventBus, NoOpEventBus>();
        services.AddScoped<IDomainEventPublisher>(_ => new TestDomainEventPublisher(
            async (domainEvent, ct) =>
            {
                var deliveredEvent = Assert.IsType<ReservationCommercialSnapshotBoundEvent>(
                    domainEvent
                );
                await using var receiverContext = CreateContext(
                    connectionString,
                    CurrentUser(tenantId)
                );
                await BuildMaterializeHandler(receiverContext, snapshotReader)
                    .Handle(
                        new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(
                            deliveredEvent
                        ),
                        ct
                    );

                // Model a successful external effect followed by a lost publish acknowledgment.
                if (Interlocked.Increment(ref publishAttempts) == 1)
                    throw new TimeoutException(
                        "Synthetic publish acknowledgment loss after receiver commit."
                    );
            }
        ));

        using var serviceProvider = services.BuildServiceProvider();
        var scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
        var registry = new OutboxContextRegistry([
            new OutboxContextRegistration(typeof(PostgreSqlFinanceDbContext)),
        ]);
        var initializer = new OutboxTableInitializer(
            scopeFactory,
            registry,
            NullLogger<OutboxTableInitializer>.Instance
        );
        await initializer.StartAsync(CancellationToken.None);
        var processor = new OutboxProcessorJob(
            scopeFactory,
            registry,
            serviceProvider.GetRequiredService<IDistributedLock>(),
            NullLogger<OutboxProcessorJob>.Instance
        );

        try
        {
            await using (var seedContext = CreateContext(connectionString, CurrentUser(tenantId)))
            {
                seedContext.OutboxMessages.Add(
                    new OutboxMessage
                    {
                        Id = outboxMessageId,
                        Type =
                            typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName!,
                        Content = JsonSerializer.Serialize(
                            @event,
                            typeof(ReservationCommercialSnapshotBoundEvent),
                            new JsonSerializerOptions
                            {
                                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            }
                        ),
                        OccurredOn = DateTime.UtcNow,
                        RetryCount = 0,
                    }
                );
                await seedContext.SaveChangesAsync();
            }

            await processor.ExecuteAsync();

            await using (
                var firstAttemptContext = CreateContext(connectionString, CurrentUser(tenantId))
            )
            {
                var pending = await firstAttemptContext
                    .OutboxMessages.AsNoTracking()
                    .SingleAsync(message => message.Id == outboxMessageId);
                Assert.Null(pending.ProcessedOn);
                Assert.Equal(1, pending.RetryCount);

                var committedInvoices = await firstAttemptContext
                    .CustomerInvoices.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(invoice =>
                        invoice.TenantId == tenantId && invoice.ReservationId == reservationId
                    )
                    .CountAsync();
                Assert.Equal(1, committedInvoices);
            }

            await processor.ExecuteAsync();

            await using (
                var verificationContext = CreateContext(connectionString, CurrentUser(tenantId))
            )
            {
                var completed = await verificationContext
                    .OutboxMessages.AsNoTracking()
                    .SingleAsync(message => message.Id == outboxMessageId);
                Assert.NotNull(completed.ProcessedOn);
                Assert.Equal(1, completed.RetryCount);

                var invoices = await verificationContext
                    .CustomerInvoices.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(invoice =>
                        invoice.TenantId == tenantId && invoice.ReservationId == reservationId
                    )
                    .ToListAsync();
                Assert.Single(invoices);

                var lines = await verificationContext
                    .CustomerInvoiceLines.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(line => line.TenantId == tenantId && line.InvoiceId == invoices[0].Id)
                    .ToListAsync();
                Assert.Single(lines);

                var receiptCount = await verificationContext
                    .InboxMessages.AsNoTracking()
                    .CountAsync(message =>
                        message.EventId == @event.EventId
                        && message.HandlerName == "finance.reservation-receivable.v1"
                    );
                Assert.Equal(1, receiptCount);
            }

            Assert.Equal(2, publishAttempts);
            await snapshotReader
                .Received(1)
                .GetConfirmedDetailAsync(tenantId, snapshotId, Arg.Any<CancellationToken>());
        }
        finally
        {
            await using var cleanupContext = CreateContext(connectionString, CurrentUser(tenantId));
            await cleanupContext
                .OutboxMessages.Where(message => message.Id == outboxMessageId)
                .ExecuteDeleteAsync();
            await RemoveReceivableAsync(connectionString, tenantId, reservationId, @event.EventId);
        }
    }

    [PostgreSqlScratchFact]
    public async Task Domain_event_receiver_failure_does_not_leak_changes_to_the_next_delivery()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var failedEvent = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid()
        );
        var successfulEvent = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid()
        );
        var sourceIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var effectIds = new Dictionary<Guid, Guid>
        {
            [failedEvent.EventId] = Guid.NewGuid(),
            [successfulEvent.EventId] = Guid.NewGuid(),
        };

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        var services = new ServiceCollection();
        services.AddScoped<PostgreSqlFinanceDbContext>(_ =>
            CreateContext(connectionString, CurrentUser(tenantId))
        );
        services.AddSingleton<IDistributedLock>(
            new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance)
        );
        services.AddScoped<IEventBus, NoOpEventBus>();
        services.AddScoped<IDomainEventPublisher>(provider =>
        {
            var receiverContext = provider.GetRequiredService<PostgreSqlFinanceDbContext>();
            return new TestDomainEventPublisher(
                async (domainEvent, ct) =>
                {
                    var delivered = Assert.IsType<ReservationCommercialSnapshotBoundEvent>(
                        domainEvent
                    );
                    receiverContext.OutboxMessages.Add(
                        new OutboxMessage
                        {
                            Id = effectIds[delivered.EventId],
                            Type = "synthetic-receiver-effect",
                            Content = delivered.EventId.ToString("N"),
                            OccurredOn = DateTime.UtcNow,
                            RetryCount = 0,
                        }
                    );

                    if (delivered.EventId == failedEvent.EventId)
                        throw new InvalidOperationException(
                            "Synthetic receiver failure after tracking its write."
                        );

                    await receiverContext.SaveChangesAsync(ct);
                }
            );
        });

        using var serviceProvider = services.BuildServiceProvider();
        var scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
        var registry = new OutboxContextRegistry([
            new OutboxContextRegistration(typeof(PostgreSqlFinanceDbContext)),
        ]);
        var initializer = new OutboxTableInitializer(
            scopeFactory,
            registry,
            NullLogger<OutboxTableInitializer>.Instance
        );
        await initializer.StartAsync(CancellationToken.None);
        var processor = new OutboxProcessorJob(
            scopeFactory,
            registry,
            serviceProvider.GetRequiredService<IDistributedLock>(),
            NullLogger<OutboxProcessorJob>.Instance
        );

        try
        {
            await using (var seedContext = CreateContext(connectionString, CurrentUser(tenantId)))
            {
                seedContext.OutboxMessages.AddRange(
                    new OutboxMessage
                    {
                        Id = sourceIds[0],
                        Type =
                            typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName!,
                        Content = JsonSerializer.Serialize(
                            failedEvent,
                            typeof(ReservationCommercialSnapshotBoundEvent),
                            new JsonSerializerOptions
                            {
                                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            }
                        ),
                        OccurredOn = DateTime.UtcNow,
                        RetryCount = 0,
                    },
                    new OutboxMessage
                    {
                        Id = sourceIds[1],
                        Type =
                            typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName!,
                        Content = JsonSerializer.Serialize(
                            successfulEvent,
                            typeof(ReservationCommercialSnapshotBoundEvent),
                            new JsonSerializerOptions
                            {
                                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            }
                        ),
                        OccurredOn = DateTime.UtcNow.AddTicks(1),
                        RetryCount = 0,
                    }
                );
                await seedContext.SaveChangesAsync();
            }

            await processor.ExecuteAsync();

            await using var verificationContext = CreateContext(
                connectionString,
                CurrentUser(tenantId)
            );
            var failed = await verificationContext
                .OutboxMessages.AsNoTracking()
                .SingleAsync(message => message.Id == sourceIds[0]);
            failed.ProcessedOn.Should().BeNull();
            failed.RetryCount.Should().Be(1);

            var successful = await verificationContext
                .OutboxMessages.AsNoTracking()
                .SingleAsync(message => message.Id == sourceIds[1]);
            successful.ProcessedOn.Should().NotBeNull();
            successful.RetryCount.Should().Be(0);

            var persistedEffects = await verificationContext
                .OutboxMessages.AsNoTracking()
                .Where(message => effectIds.Values.Contains(message.Id))
                .Select(message => message.Id)
                .ToListAsync();
            persistedEffects
                .Should()
                .ContainSingle()
                .Which.Should()
                .Be(effectIds[successfulEvent.EventId]);
        }
        finally
        {
            await using var cleanupContext = CreateContext(connectionString, CurrentUser(tenantId));
            var fixtureIds = sourceIds.Concat(effectIds.Values).ToArray();
            await cleanupContext
                .OutboxMessages.Where(message => fixtureIds.Contains(message.Id))
                .ExecuteDeleteAsync();
        }
    }

    [PostgreSqlScratchFact]
    public async Task Outbox_processor_propagates_requested_cancellation_without_consuming_retry()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var @event = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid()
        );
        var outboxMessageId = @event.EventId;
        using var cancellation = new CancellationTokenSource();

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        var services = new ServiceCollection();
        services.AddScoped<PostgreSqlFinanceDbContext>(_ =>
            CreateContext(connectionString, CurrentUser(tenantId))
        );
        services.AddSingleton<IDistributedLock>(
            new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance)
        );
        services.AddScoped<IEventBus, NoOpEventBus>();
        services.AddScoped<IDomainEventPublisher>(_ => new TestDomainEventPublisher(
            (_, token) =>
            {
                cancellation.Cancel();
                return Task.FromCanceled(token);
            }
        ));

        using var serviceProvider = services.BuildServiceProvider();
        var scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
        var registry = new OutboxContextRegistry([
            new OutboxContextRegistration(typeof(PostgreSqlFinanceDbContext)),
        ]);
        var initializer = new OutboxTableInitializer(
            scopeFactory,
            registry,
            NullLogger<OutboxTableInitializer>.Instance
        );
        await initializer.StartAsync(CancellationToken.None);
        var processor = new OutboxProcessorJob(
            scopeFactory,
            registry,
            serviceProvider.GetRequiredService<IDistributedLock>(),
            NullLogger<OutboxProcessorJob>.Instance
        );

        try
        {
            await using (var seedContext = CreateContext(connectionString, CurrentUser(tenantId)))
            {
                seedContext.OutboxMessages.Add(
                    new OutboxMessage
                    {
                        Id = outboxMessageId,
                        Type =
                            typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName!,
                        Content = JsonSerializer.Serialize(
                            @event,
                            typeof(ReservationCommercialSnapshotBoundEvent),
                            new JsonSerializerOptions
                            {
                                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            }
                        ),
                        OccurredOn = DateTime.UtcNow,
                        RetryCount = 0,
                    }
                );
                await seedContext.SaveChangesAsync();
            }

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                processor.ExecuteAsync(cancellation.Token)
            );

            await using var verificationContext = CreateContext(
                connectionString,
                CurrentUser(tenantId)
            );
            var pending = await verificationContext
                .OutboxMessages.AsNoTracking()
                .SingleAsync(message => message.Id == outboxMessageId);
            Assert.Null(pending.ProcessedOn);
            Assert.Equal(0, pending.RetryCount);
            Assert.Null(pending.Error);
        }
        finally
        {
            await using var cleanupContext = CreateContext(connectionString, CurrentUser(tenantId));
            await cleanupContext
                .OutboxMessages.Where(message => message.Id == outboxMessageId)
                .ExecuteDeleteAsync();
        }
    }

    [PostgreSqlScratchFact]
    public async Task Outbox_processor_quarantines_poison_event_and_delivers_later_valid_event()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var poisonMessageId = Guid.NewGuid();
        var validEvent = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid()
        );
        var validMessageId = validEvent.EventId;
        var validEventDeliveries = 0;

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        var services = new ServiceCollection();
        services.AddScoped<PostgreSqlFinanceDbContext>(_ =>
            CreateContext(connectionString, CurrentUser(tenantId))
        );
        services.AddSingleton<IDistributedLock>(
            new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance)
        );
        services.AddScoped<IEventBus, NoOpEventBus>();
        services.AddScoped<IDomainEventPublisher>(_ => new TestDomainEventPublisher(
            (_, _) =>
            {
                Interlocked.Increment(ref validEventDeliveries);
                return Task.CompletedTask;
            }
        ));

        using var serviceProvider = services.BuildServiceProvider();
        var scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
        var registry = new OutboxContextRegistry([
            new OutboxContextRegistration(typeof(PostgreSqlFinanceDbContext)),
        ]);
        var initializer = new OutboxTableInitializer(
            scopeFactory,
            registry,
            NullLogger<OutboxTableInitializer>.Instance
        );
        await initializer.StartAsync(CancellationToken.None);
        var processor = new OutboxProcessorJob(
            scopeFactory,
            registry,
            serviceProvider.GetRequiredService<IDistributedLock>(),
            NullLogger<OutboxProcessorJob>.Instance
        );

        try
        {
            await using (var seedContext = CreateContext(connectionString, CurrentUser(tenantId)))
            {
                seedContext.OutboxMessages.AddRange(
                    new OutboxMessage
                    {
                        Id = poisonMessageId,
                        Type = "Missing.OutboxEvent, Missing.Assembly",
                        Content = "{}",
                        OccurredOn = DateTime.UtcNow.AddMinutes(-1),
                        RetryCount = 0,
                    },
                    new OutboxMessage
                    {
                        Id = validMessageId,
                        Type =
                            typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName!,
                        Content = JsonSerializer.Serialize(
                            validEvent,
                            typeof(ReservationCommercialSnapshotBoundEvent),
                            new JsonSerializerOptions
                            {
                                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            }
                        ),
                        OccurredOn = DateTime.UtcNow,
                        RetryCount = 0,
                    }
                );
                await seedContext.SaveChangesAsync();
            }

            await processor.ExecuteAsync();

            await using (
                var verificationContext = CreateContext(connectionString, CurrentUser(tenantId))
            )
            {
                var poison = await verificationContext
                    .OutboxMessages.AsNoTracking()
                    .SingleAsync(message => message.Id == poisonMessageId);
                var delivered = await verificationContext
                    .OutboxMessages.AsNoTracking()
                    .SingleAsync(message => message.Id == validMessageId);
                Assert.Null(poison.ProcessedOn);
                Assert.Equal(5, poison.RetryCount);
                Assert.Equal("DisallowedOrUnknownEventType", poison.Error);
                Assert.NotNull(delivered.ProcessedOn);
                Assert.Equal(0, delivered.RetryCount);
            }

            await processor.ExecuteAsync();
            Assert.Equal(1, Volatile.Read(ref validEventDeliveries));
        }
        finally
        {
            await using var cleanupContext = CreateContext(connectionString, CurrentUser(tenantId));
            await cleanupContext
                .OutboxMessages.Where(message =>
                    message.Id == poisonMessageId || message.Id == validMessageId
                )
                .ExecuteDeleteAsync();
        }
    }

    [PostgreSqlScratchFact]
    public async Task Concurrent_outbox_invocations_dispatch_the_postgresql_batch_once()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var @event = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid()
        );
        var messageId = @event.EventId;
        var occurredOn = @event.OccurredOn;
        var publishCount = 0;
        Guid? dispatchedEventId = null;
        DateTime? dispatchedOccurredOn = null;
        var publishEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releasePublish = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        var services = new ServiceCollection();
        services.AddScoped<PostgreSqlFinanceDbContext>(_ =>
            CreateContext(connectionString, CurrentUser(tenantId))
        );
        services.AddSingleton<IDistributedLock>(
            new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance)
        );
        services.AddScoped<IEventBus, NoOpEventBus>();
        services.AddScoped<IDomainEventPublisher>(_ => new TestDomainEventPublisher(
            async (domainEvent, ct) =>
            {
                if (
                    domainEvent is not ReservationCommercialSnapshotBoundEvent dispatchedEvent
                    || dispatchedEvent.ReservationId != @event.ReservationId
                )
                    return;

                dispatchedEventId = dispatchedEvent.EventId;
                dispatchedOccurredOn = dispatchedEvent.OccurredOn;
                Interlocked.Increment(ref publishCount);
                publishEntered.TrySetResult();
                await releasePublish.Task.WaitAsync(ct);
            }
        ));

        using var serviceProvider = services.BuildServiceProvider();
        var scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
        var registry = new OutboxContextRegistry([
            new OutboxContextRegistration(typeof(PostgreSqlFinanceDbContext)),
        ]);
        var initializer = new OutboxTableInitializer(
            scopeFactory,
            registry,
            NullLogger<OutboxTableInitializer>.Instance
        );
        await initializer.StartAsync(CancellationToken.None);
        var processor = new OutboxProcessorJob(
            scopeFactory,
            registry,
            serviceProvider.GetRequiredService<IDistributedLock>(),
            NullLogger<OutboxProcessorJob>.Instance
        );

        try
        {
            await using (var seedContext = CreateContext(connectionString, CurrentUser(tenantId)))
            {
                seedContext.OutboxMessages.Add(
                    new OutboxMessage
                    {
                        Id = messageId,
                        Type =
                            typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName!,
                        Content = JsonSerializer.Serialize(
                            @event,
                            typeof(ReservationCommercialSnapshotBoundEvent),
                            new JsonSerializerOptions
                            {
                                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                            }
                        ),
                        // This dedicated fixture must be selected even if previous acceptance runs
                        // left older pending synthetic rows in the shared scratch database.
                        OccurredOn = DateTime.UnixEpoch,
                        RetryCount = 0,
                    }
                );
                await seedContext.SaveChangesAsync();
            }

            var firstWorker = Task.Run(() => processor.ExecuteAsync());
            await publishEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await processor.ExecuteAsync();
            Assert.Equal(1, Volatile.Read(ref publishCount));

            releasePublish.TrySetResult();
            await firstWorker.WaitAsync(TimeSpan.FromSeconds(10));

            await using var verificationContext = CreateContext(
                connectionString,
                CurrentUser(tenantId)
            );
            var processedMessage = await verificationContext
                .OutboxMessages.AsNoTracking()
                .SingleAsync(message => message.Id == messageId);
            Assert.NotNull(processedMessage.ProcessedOn);
            Assert.Equal(0, processedMessage.RetryCount);
            Assert.Equal(1, Volatile.Read(ref publishCount));
            Assert.Equal(messageId, dispatchedEventId);
            Assert.Equal(occurredOn, dispatchedOccurredOn);
        }
        finally
        {
            releasePublish.TrySetResult();
            await using var cleanupContext = CreateContext(connectionString, CurrentUser(tenantId));
            await cleanupContext
                .OutboxMessages.Where(message => message.Id == messageId)
                .ExecuteDeleteAsync();
        }
    }

    [PostgreSqlScratchFact]
    public async Task Outbox_initializer_renames_legacy_schema_and_preserves_pending_messages()
    {
        var databaseConnection = RequireApprovedConnection();
        var schemaName = $"outbox_legacy_{Guid.NewGuid():N}";
        var outboxMessageId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var scopedBuilder = new NpgsqlConnectionStringBuilder(databaseConnection)
        {
            SearchPath = schemaName,
        };
        var scopedConnection = scopedBuilder.ConnectionString;

        await using (var schemaConnection = new NpgsqlConnection(databaseConnection))
        {
            await schemaConnection.OpenAsync();
            await using var createSchema = new NpgsqlCommand(
                $"CREATE SCHEMA \"{schemaName}\"",
                schemaConnection
            );
            await createSchema.ExecuteNonQueryAsync();
        }

        try
        {
            await using (var legacyConnection = new NpgsqlConnection(scopedConnection))
            {
                await legacyConnection.OpenAsync();
                await using var createLegacyTables = new NpgsqlCommand(
                    """
                    CREATE TABLE "OutboxMessages" (
                        "Id" UUID NOT NULL,
                        "Type" VARCHAR(500) NOT NULL,
                        "Content" TEXT NOT NULL,
                        "OccurredOn" TIMESTAMP NOT NULL,
                        "ProcessedOn" TIMESTAMP NULL,
                        "RetryCount" INTEGER NOT NULL DEFAULT 0,
                        "Error" TEXT NULL,
                        CONSTRAINT "PK_OutboxMessages" PRIMARY KEY ("Id")
                    );
                    CREATE INDEX "IX_OutboxMessages_ProcessedOn"
                        ON "OutboxMessages" ("ProcessedOn");
                    CREATE TABLE "InboxMessages" (
                        "EventId" UUID NOT NULL,
                        "HandlerName" VARCHAR(500) NOT NULL,
                        "ProcessedOn" TIMESTAMP NOT NULL,
                        CONSTRAINT "PK_InboxMessages" PRIMARY KEY ("EventId", "HandlerName")
                    );
                    CREATE INDEX "IX_InboxMessages_ProcessedOn"
                        ON "InboxMessages" ("ProcessedOn");
                    INSERT INTO "OutboxMessages" ("Id", "Type", "Content", "OccurredOn", "RetryCount")
                    VALUES (@messageId, 'Legacy.Event', '{}', TIMESTAMP '2026-10-14 00:00:00', 2);
                    """,
                    legacyConnection
                );
                createLegacyTables.Parameters.AddWithValue("messageId", outboxMessageId);
                await createLegacyTables.ExecuteNonQueryAsync();
            }

            var services = new ServiceCollection();
            services.AddScoped<LegacySchemaFinanceDbContext>(_ =>
                CreateContextInSchema(scopedConnection, CurrentUser(tenantId), schemaName)
            );
            using var serviceProvider = services.BuildServiceProvider();
            var registry = new OutboxContextRegistry([
                new OutboxContextRegistration(typeof(LegacySchemaFinanceDbContext)),
            ]);
            var initializer = new OutboxTableInitializer(
                serviceProvider.GetRequiredService<IServiceScopeFactory>(),
                registry,
                NullLogger<OutboxTableInitializer>.Instance
            );

            await initializer.StartAsync(CancellationToken.None);

            await using var verificationContext = CreateContextInSchema(
                scopedConnection,
                CurrentUser(tenantId),
                schemaName
            );
            var preserved = await verificationContext
                .OutboxMessages.AsNoTracking()
                .SingleAsync(message => message.Id == outboxMessageId);
            Assert.Equal("Legacy.Event", preserved.Type);
            Assert.Equal("{}", preserved.Content);
            Assert.Equal(2, preserved.RetryCount);
            Assert.Null(preserved.ProcessedOn);
            await verificationContext.InboxMessages.AsNoTracking().CountAsync();
        }
        finally
        {
            await using var cleanupConnection = new NpgsqlConnection(databaseConnection);
            await cleanupConnection.OpenAsync();
            await using var dropSchema = new NpgsqlCommand(
                $"DROP SCHEMA IF EXISTS \"{schemaName}\" CASCADE",
                cleanupConnection
            );
            await dropSchema.ExecuteNonQueryAsync();
        }
    }

    [PostgreSqlScratchFact]
    public async Task AllocatePayment_ConcurrentSameKeyRecoversMatchingWinnerAndConflictsOnChangedPayload()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var payerId = Guid.NewGuid();

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        (Guid PaymentId, Guid InvoiceId)? samePayloadFixture = null;
        (Guid PaymentId, Guid InvoiceId)? changedPayloadFixture = null;
        var samePayloadKey = $"pg-allocation-same-{Guid.NewGuid():N}";
        var changedPayloadKey = $"pg-allocation-change-{Guid.NewGuid():N}";

        try
        {
            samePayloadFixture = await SeedAllocationFixtureAsync(
                connectionString,
                tenantId,
                customerId,
                payerId,
                "same-payload"
            );
            changedPayloadFixture = await SeedAllocationFixtureAsync(
                connectionString,
                tenantId,
                customerId,
                payerId,
                "changed-payload"
            );

            var samePayloadResults = await RaceAllocationRequestsAsync(
                connectionString,
                tenantId,
                samePayloadFixture.Value.PaymentId,
                samePayloadFixture.Value.InvoiceId,
                samePayloadKey,
                amountA: 40m,
                amountB: 40m
            );

            samePayloadResults.Count(result => result.IsSuccess).Should().Be(2);
            samePayloadResults
                .Count(result => result.IsSuccess && result.Value.WasIdempotentReplay)
                .Should()
                .Be(1);

            var changedPayloadResults = await RaceAllocationRequestsAsync(
                connectionString,
                tenantId,
                changedPayloadFixture.Value.PaymentId,
                changedPayloadFixture.Value.InvoiceId,
                changedPayloadKey,
                amountA: 25m,
                amountB: 30m
            );

            changedPayloadResults.Count(result => result.IsSuccess).Should().Be(1);
            var conflict = changedPayloadResults.Single(result => result.IsFailure);
            conflict.Error.Code.Should().Be(ErrorCodes.OperationConflict);

            await using var verifyContext = CreateContext(connectionString, CurrentUser(tenantId));
            var allocations = await verifyContext
                .PaymentAllocations.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row =>
                    row.TenantId == tenantId
                    && (
                        row.IdempotencyKey == samePayloadKey
                        || row.IdempotencyKey == changedPayloadKey
                    )
                )
                .ToListAsync();
            allocations.Should().HaveCount(2);
            allocations.Single(row => row.IdempotencyKey == samePayloadKey).Amount.Should().Be(40m);

            var changedWinner = allocations.Single(row => row.IdempotencyKey == changedPayloadKey);
            changedWinner.Amount.Should().BeOneOf(25m, 30m);

            var changedPayment = await verifyContext
                .RecordedPayments.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.Id == changedPayloadFixture.Value.PaymentId);
            changedPayment.AllocatedAmount.Should().Be(changedWinner.Amount);
            var changedInvoice = await verifyContext
                .CustomerInvoices.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.Id == changedPayloadFixture.Value.InvoiceId);
            changedInvoice.PaidAmount.Should().Be(changedWinner.Amount);

            var persistedPayment = await verifyContext
                .RecordedPayments.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.Id == samePayloadFixture.Value.PaymentId);
            persistedPayment.AllocatedAmount.Should().Be(40m);
            var persistedInvoice = await verifyContext
                .CustomerInvoices.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.Id == samePayloadFixture.Value.InvoiceId);
            persistedInvoice.PaidAmount.Should().Be(40m);
        }
        finally
        {
            if (samePayloadFixture.HasValue)
                await RemoveAllocationFixtureAsync(
                    connectionString,
                    tenantId,
                    samePayloadFixture.Value.PaymentId,
                    samePayloadFixture.Value.InvoiceId
                );
            if (changedPayloadFixture.HasValue)
                await RemoveAllocationFixtureAsync(
                    connectionString,
                    tenantId,
                    changedPayloadFixture.Value.PaymentId,
                    changedPayloadFixture.Value.InvoiceId
                );
        }
    }

    [PostgreSqlScratchFact]
    public async Task Same_key_is_isolated_across_payment_and_allocation_operation_namespaces()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var sharedKey = $"pg-cross-operation-{Guid.NewGuid():N}";
        (Guid PaymentId, Guid InvoiceId)? fixture = null;

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        await using (var versionContext = CreateContext(connectionString, CurrentUser(tenantId)))
        {
            await versionContext.Database.OpenConnectionAsync();
            try
            {
                _output.WriteLine(
                    $"postgresql_server_version={versionContext.Database.GetDbConnection().ServerVersion}"
                );
            }
            finally
            {
                await versionContext.Database.CloseConnectionAsync();
            }
        }

        try
        {
            fixture = await SeedAllocationFixtureAsync(
                connectionString,
                tenantId,
                customerId,
                payerId,
                "cross-operation"
            );

            var payment = await HandlePaymentAsync(
                connectionString,
                tenantId,
                payerId,
                sharedKey,
                amount: 90m
            );
            Assert.True(payment.IsSuccess);
            Assert.False(payment.Value.WasIdempotentReplay);

            await using (
                var allocationContext = CreateContext(connectionString, AllocationUser(tenantId))
            )
            {
                var allocation = await BuildAllocationHandler(
                        allocationContext,
                        AllocationUser(tenantId)
                    )
                    .Handle(
                        new AllocatePaymentCommand(
                            fixture.Value.PaymentId.ToString("D"),
                            fixture.Value.InvoiceId.ToString("D"),
                            60m,
                            sharedKey
                        ),
                        CancellationToken.None
                    );

                Assert.True(allocation.IsSuccess);
                Assert.False(allocation.Value.WasIdempotentReplay);
            }

            var paymentReplay = await HandlePaymentAsync(
                connectionString,
                tenantId,
                payerId,
                sharedKey,
                amount: 90m
            );
            Assert.True(paymentReplay.IsSuccess);
            Assert.True(paymentReplay.Value.WasIdempotentReplay);

            await using (
                var allocationContext = CreateContext(connectionString, AllocationUser(tenantId))
            )
            {
                var allocationReplay = await BuildAllocationHandler(
                        allocationContext,
                        AllocationUser(tenantId)
                    )
                    .Handle(
                        new AllocatePaymentCommand(
                            fixture.Value.PaymentId.ToString("D"),
                            fixture.Value.InvoiceId.ToString("D"),
                            60m,
                            sharedKey
                        ),
                        CancellationToken.None
                    );

                Assert.True(allocationReplay.IsSuccess);
                Assert.True(allocationReplay.Value.WasIdempotentReplay);
            }

            await using var verification = CreateContext(connectionString, CurrentUser(tenantId));
            var payments = await verification
                .RecordedPayments.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.IdempotencyKey == sharedKey)
                .ToListAsync();
            Assert.Single(payments);
            Assert.Equal(90m, payments[0].Amount);

            var allocations = await verification
                .PaymentAllocations.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.IdempotencyKey == sharedKey)
                .ToListAsync();
            Assert.Single(allocations);
            Assert.Equal(60m, allocations[0].Amount);

            var paymentAggregate = await verification
                .RecordedPayments.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == fixture.Value.PaymentId);
            Assert.Equal(60m, paymentAggregate.AllocatedAmount);
            var invoice = await verification
                .CustomerInvoices.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == fixture.Value.InvoiceId);
            Assert.Equal(60m, invoice.PaidAmount);
        }
        finally
        {
            if (fixture.HasValue)
                await RemoveAllocationFixtureAsync(
                    connectionString,
                    tenantId,
                    fixture.Value.PaymentId,
                    fixture.Value.InvoiceId
                );
            await RemoveTestPaymentAsync(connectionString, tenantId, sharedKey);
        }
    }

    [PostgreSqlScratchFact]
    public async Task RecordPayment_ConcurrentReplayAndPayloadConflict_AreDurableAndAtomic()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var samePayloadKey = $"pg-same-{Guid.NewGuid():N}";
        var changedPayloadKey = $"pg-change-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
        {
            await migrationContext.Database.MigrateAsync();
        }

        try
        {
            var samePayloadResults = await RacePaymentRequestsAsync(
                connectionString,
                tenantId,
                payerId,
                samePayloadKey,
                amountA: 75m,
                amountB: 75m
            );

            samePayloadResults.Count(result => result.IsSuccess).Should().Be(2);
            samePayloadResults
                .Count(result => result.IsSuccess && result.Value.WasIdempotentReplay)
                .Should()
                .Be(1);

            var changedPayloadResults = await RacePaymentRequestsAsync(
                connectionString,
                tenantId,
                payerId,
                changedPayloadKey,
                amountA: 80m,
                amountB: 81m
            );

            changedPayloadResults.Count(result => result.IsSuccess).Should().Be(1);
            var conflict = changedPayloadResults.Single(result => result.IsFailure);
            conflict.Error.Code.Should().Be(ErrorCodes.OperationConflict);

            await using var verifyContext = CreateContext(connectionString, CurrentUser(tenantId));
            var rows = await verifyContext
                .RecordedPayments.IgnoreQueryFilters()
                .Where(payment =>
                    payment.IdempotencyKey == samePayloadKey
                    || payment.IdempotencyKey == changedPayloadKey
                )
                .ToListAsync();
            rows.Should().HaveCount(2);
            rows.Single(payment => payment.IdempotencyKey == samePayloadKey)
                .Amount.Should()
                .Be(75m);
            rows.Single(payment => payment.IdempotencyKey == changedPayloadKey)
                .Amount.Should()
                .BeOneOf(80m, 81m);

            var replay = await HandlePaymentAsync(
                connectionString,
                tenantId,
                payerId,
                samePayloadKey,
                75m
            );
            replay.IsSuccess.Should().BeTrue();
            replay.Value.WasIdempotentReplay.Should().BeTrue();

            var changedRetry = await HandlePaymentAsync(
                connectionString,
                tenantId,
                payerId,
                samePayloadKey,
                76m
            );
            changedRetry.IsFailure.Should().BeTrue();
            changedRetry.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        }
        finally
        {
            await RemoveTestPaymentAsync(connectionString, tenantId, samePayloadKey);
            await RemoveTestPaymentAsync(connectionString, tenantId, changedPayloadKey);
        }
    }

    [PostgreSqlScratchFact]
    public async Task RecordPayment_ReplayRequiresCurrentPermissionAndDoesNotExposeTheStoredResult()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var idempotencyKey = $"revoked-permission-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
        {
            await migrationContext.Database.MigrateAsync();
            await migrationContext.Database.OpenConnectionAsync();
            try
            {
                _output.WriteLine(
                    $"postgresql_server_version={migrationContext.Database.GetDbConnection().ServerVersion}"
                );
            }
            finally
            {
                await migrationContext.Database.CloseConnectionAsync();
            }
        }
        await InitializeOutboxTablesAsync(connectionString, tenantId);

        try
        {
            var created = await HandlePaymentAsync(
                connectionString,
                tenantId,
                payerId,
                idempotencyKey,
                73m
            );
            created.IsSuccess.Should().BeTrue();
            created.Value.WasIdempotentReplay.Should().BeFalse();

            var revokedUser = FakeCurrentUser
                .Authenticated()
                .WithUsername("finance-replay-permission-revoked")
                .ForTenant(tenantId);
            await using (var replayContext = CreateContext(connectionString, revokedUser))
            {
                var replay = await BuildHandler(replayContext, tenantId, payerId, revokedUser)
                    .Handle(Command(payerId, idempotencyKey, 73m), CancellationToken.None);

                replay.IsFailure.Should().BeTrue();
                replay.Error.Code.Should().Be(ErrorCodes.Forbidden);
            }

            await using var verificationContext = CreateContext(
                connectionString,
                CurrentUser(tenantId)
            );
            var matchingPayments = await verificationContext
                .RecordedPayments.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(payment =>
                    payment.TenantId == tenantId && payment.IdempotencyKey == idempotencyKey
                )
                .ToListAsync();
            matchingPayments.Should().ContainSingle();
            matchingPayments[0].Amount.Should().Be(73m);
        }
        finally
        {
            await RemoveTestPaymentAsync(connectionString, tenantId, idempotencyKey);
        }
    }

    [PostgreSqlScratchFact]
    public async Task AllocatePayment_ReplayRequiresCurrentPermissionAndDoesNotExposeTheStoredResult()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var idempotencyKey = $"revoked-allocation-permission-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        var fixture = await SeedAllocationFixtureAsync(
            connectionString,
            tenantId,
            customerId,
            payerId,
            "revoked-permission"
        );
        try
        {
            var authorizedUser = AllocationUser(tenantId);
            await using (var createContext = CreateContext(connectionString, authorizedUser))
            {
                var created = await BuildAllocationHandler(createContext, authorizedUser)
                    .Handle(
                        new AllocatePaymentCommand(
                            fixture.PaymentId.ToString("D"),
                            fixture.InvoiceId.ToString("D"),
                            40m,
                            idempotencyKey
                        ),
                        CancellationToken.None
                    );

                created.IsSuccess.Should().BeTrue();
                created.Value.WasIdempotentReplay.Should().BeFalse();
            }

            var revokedUser = FakeCurrentUser
                .Authenticated()
                .WithUsername("finance-allocation-replay-permission-revoked")
                .ForTenant(tenantId);
            await using (var replayContext = CreateContext(connectionString, revokedUser))
            {
                var replay = await BuildAllocationHandler(replayContext, revokedUser)
                    .Handle(
                        new AllocatePaymentCommand(
                            fixture.PaymentId.ToString("D"),
                            fixture.InvoiceId.ToString("D"),
                            40m,
                            idempotencyKey
                        ),
                        CancellationToken.None
                    );

                replay.IsFailure.Should().BeTrue();
                replay.Error.Code.Should().Be(ErrorCodes.Forbidden);
            }

            await using var verificationContext = CreateContext(
                connectionString,
                CurrentUser(tenantId)
            );
            var allocations = await verificationContext
                .PaymentAllocations.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.IdempotencyKey == idempotencyKey)
                .ToListAsync();
            allocations.Should().ContainSingle();
            allocations[0].Amount.Should().Be(40m);

            var payment = await verificationContext
                .RecordedPayments.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == fixture.PaymentId);
            payment.AllocatedAmount.Should().Be(40m);
            var invoice = await verificationContext
                .CustomerInvoices.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == fixture.InvoiceId);
            invoice.PaidAmount.Should().Be(40m);
        }
        finally
        {
            await RemoveAllocationFixtureAsync(
                connectionString,
                tenantId,
                fixture.PaymentId,
                fixture.InvoiceId
            );
        }
    }

    [PostgreSqlScratchFact]
    public async Task RefundPayment_ReplayRequiresCurrentPermissionAndDoesNotExposeTheStoredResult()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var idempotencyKey = $"revoked-refund-permission-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        await RemoveRefundReplayAuthorizationFixturesAsync(connectionString);
        var fixture = await SeedAllocationFixtureAsync(
            connectionString,
            tenantId,
            customerId,
            payerId,
            "refund-revoked-permission"
        );
        try
        {
            var allocationUser = AllocationUser(tenantId);
            await using (var allocationContext = CreateContext(connectionString, allocationUser))
            {
                var allocation = await BuildAllocationHandler(allocationContext, allocationUser)
                    .Handle(
                        new AllocatePaymentCommand(
                            fixture.PaymentId.ToString("D"),
                            fixture.InvoiceId.ToString("D"),
                            100m,
                            $"refund-origin-allocation-{Guid.NewGuid():N}"
                        ),
                        CancellationToken.None
                    );
                allocation.IsSuccess.Should().BeTrue();
            }

            var authorizedUser = RefundUser(tenantId);
            await using (var createContext = CreateContext(connectionString, authorizedUser))
            {
                var created = await BuildRefundHandler(createContext, authorizedUser)
                    .Handle(
                        RefundCommand(fixture.PaymentId, fixture.InvoiceId, 20m, idempotencyKey),
                        CancellationToken.None
                    );

                created.IsSuccess.Should().BeTrue();
                created.Value.WasIdempotentReplay.Should().BeFalse();
            }

            var revokedUser = FakeCurrentUser
                .Authenticated()
                .WithUsername("finance-refund-replay-permission-revoked")
                .ForTenant(tenantId);
            await using (var replayContext = CreateContext(connectionString, revokedUser))
            {
                var replay = await BuildRefundHandler(replayContext, revokedUser)
                    .Handle(
                        RefundCommand(fixture.PaymentId, fixture.InvoiceId, 20m, idempotencyKey),
                        CancellationToken.None
                    );

                replay.IsFailure.Should().BeTrue();
                replay.Error.Code.Should().Be(ErrorCodes.Forbidden);
            }

            await using var verificationContext = CreateContext(
                connectionString,
                CurrentUser(tenantId)
            );
            var refunds = await verificationContext
                .PaymentRefunds.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.IdempotencyKey == idempotencyKey)
                .ToListAsync();
            refunds.Should().ContainSingle();
            refunds[0].Amount.Should().Be(20m);

            var payment = await verificationContext
                .RecordedPayments.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == fixture.PaymentId);
            payment.AllocatedAmount.Should().Be(80m);
            var invoice = await verificationContext
                .CustomerInvoices.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == fixture.InvoiceId);
            invoice.PaidAmount.Should().Be(80m);
        }
        finally
        {
            await RemoveRefundReplayAuthorizationFixturesAsync(connectionString);
        }
    }

    [PostgreSqlScratchFact]
    public async Task RecordPayment_CommitAcknowledgmentLoss_ReplayReturnsTheSingleCommittedPayment()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var idempotencyKey = $"commit-ack-loss-{Guid.NewGuid():N}";
        var committedPaymentId = Guid.Empty;

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (
                var lostAcknowledgmentContext = CreateContext(
                    connectionString,
                    CurrentUser(tenantId),
                    new ThrowOnceAfterPaymentCommitInterceptor(idempotencyKey)
                )
            )
            {
                var handler = BuildHandler(lostAcknowledgmentContext, tenantId, payerId);
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    handler.Handle(Command(payerId, idempotencyKey, 79m), CancellationToken.None)
                );
            }

            await using (
                var verifyCommittedContext = CreateContext(connectionString, CurrentUser(tenantId))
            )
            {
                var committed = await verifyCommittedContext
                    .RecordedPayments.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(payment =>
                        payment.TenantId == tenantId && payment.IdempotencyKey == idempotencyKey
                    )
                    .ToListAsync();
                var payment = Assert.Single(committed);
                Assert.Equal(79m, payment.Amount);
                committedPaymentId = payment.Id;
            }

            var replay = await HandlePaymentAsync(
                connectionString,
                tenantId,
                payerId,
                idempotencyKey,
                79m
            );
            Assert.True(replay.IsSuccess, replay.IsFailure ? replay.Error.Message : null);
            Assert.True(replay.Value.WasIdempotentReplay);
            Assert.Equal(committedPaymentId.ToString("D"), replay.Value.Id);

            await using var verifyReplayContext = CreateContext(
                connectionString,
                CurrentUser(tenantId)
            );
            var finalPayments = await verifyReplayContext
                .RecordedPayments.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(payment =>
                    payment.TenantId == tenantId && payment.IdempotencyKey == idempotencyKey
                )
                .ToListAsync();
            Assert.Single(finalPayments);
            Assert.Equal(79m, finalPayments[0].Amount);
        }
        finally
        {
            await RemoveTestPaymentAsync(connectionString, tenantId, idempotencyKey);
        }
    }

    [PostgreSqlScratchFact]
    public async Task Refund_ConcurrentReplayAndChangedPayloadConflictAreDurableAndAtomic()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var samePayloadKey = $"pg-refund-same-{Guid.NewGuid():N}";
        var changedPayloadKey = $"pg-refund-change-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, RefundUser(tenantId)))
            await migrationContext.Database.MigrateAsync();
        await InitializeOutboxTablesAsync(connectionString, tenantId);

        try
        {
            await using (var seedContext = CreateContext(connectionString, RefundUser(tenantId)))
            {
                seedContext.RecordedPayments.Add(
                    new RecordedPayment
                    {
                        Id = paymentId,
                        TenantId = tenantId,
                        PaymentNumber = $"PAY-{Guid.NewGuid():N}",
                        CurrencyCode = "USD",
                        Amount = 100m,
                        AllocatedAmount = 100m,
                        Status = PaymentStatus.Allocated,
                        Method = PaymentMethod.Cash,
                        PayerContactId = payerId,
                        RecordedAtUtc = DateTime.UtcNow,
                        RecordedByActorId = Guid.NewGuid(),
                        IdempotencyKey = $"pg-refund-origin-{Guid.NewGuid():N}",
                    }
                );
                seedContext.CustomerInvoices.Add(
                    new CustomerInvoice
                    {
                        Id = invoiceId,
                        TenantId = tenantId,
                        InvoiceNumber = $"INV-{Guid.NewGuid():N}",
                        CustomerContactId = customerId,
                        PayerContactId = payerId,
                        CurrencyCode = "USD",
                        SubtotalAmount = 100m,
                        DiscountAmount = 0m,
                        TaxAmount = 0m,
                        TotalAmount = 100m,
                        PaidAmount = 100m,
                        Status = InvoiceStatus.Paid,
                        IssuedAtUtc = DateTime.UtcNow,
                    }
                );
                seedContext.PaymentAllocations.Add(
                    new PaymentAllocation
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PaymentId = paymentId,
                        InvoiceId = invoiceId,
                        Amount = 100m,
                        AllocatedAtUtc = DateTime.UtcNow,
                        IdempotencyKey = $"pg-refund-allocation-origin-{Guid.NewGuid():N}",
                    }
                );
                await seedContext.SaveChangesAsync();
            }

            var samePayloadResults = await RaceRefundRequestsAsync(
                connectionString,
                tenantId,
                paymentId,
                invoiceId,
                samePayloadKey,
                40m,
                40m
            );
            Assert.Equal(2, samePayloadResults.Count(result => result.IsSuccess));
            Assert.Single(samePayloadResults, result =>
                result.IsSuccess && result.Value.WasIdempotentReplay
            );

            var changedPayloadResults = await RaceRefundRequestsAsync(
                connectionString,
                tenantId,
                paymentId,
                invoiceId,
                changedPayloadKey,
                25m,
                30m
            );
            Assert.Single(changedPayloadResults, result => result.IsSuccess);
            var conflict = Assert.Single(changedPayloadResults, result => result.IsFailure);
            Assert.Equal(ErrorCodes.OperationConflict, conflict.Error.Code);

            await using var verificationContext = CreateContext(
                connectionString,
                RefundUser(tenantId)
            );
            var refunds = await verificationContext
                .PaymentRefunds.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(refund =>
                    refund.TenantId == tenantId && refund.RecordedPaymentId == paymentId
                )
                .ToListAsync();
            Assert.Equal(2, refunds.Count);
            Assert.Equal(
                40m,
                refunds.Single(refund => refund.IdempotencyKey == samePayloadKey).Amount
            );
            var changedWinner = refunds.Single(refund =>
                refund.IdempotencyKey == changedPayloadKey
            );
            Assert.Contains(changedWinner.Amount, new[] { 25m, 30m });

            var payment = await verificationContext
                .RecordedPayments.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == paymentId);
            var invoice = await verificationContext
                .CustomerInvoices.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == invoiceId);
            Assert.Equal(60m - changedWinner.Amount, payment.AllocatedAmount);
            Assert.Equal(payment.AllocatedAmount, invoice.PaidAmount);
            Assert.Equal(
                100m,
                await verificationContext
                    .PaymentAllocations.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && row.PaymentId == paymentId
                        && row.InvoiceId == invoiceId
                    )
                    .SumAsync(row => row.Amount)
            );
        }
        finally
        {
            await RemoveRefundFixtureAsync(connectionString, tenantId, paymentId, invoiceId);
        }
    }

    [PostgreSqlScratchFact]
    public async Task Failed_save_retry_coalesces_audit_snapshot_in_finance_context()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var idempotencyKey = $"pg-audit-retry-{Guid.NewGuid():N}";
        const string failedSnapshot = "Synthetic failed-save snapshot";
        const string retriedSnapshot = "Synthetic retried-save snapshot";

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();
        await InitializeOutboxTablesAsync(connectionString, tenantId);

        var auditServices = new ServiceCollection();
        auditServices.AddScoped<ICurrentUser>(_ => CurrentUser(tenantId));
        using var auditProvider = auditServices.BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            auditProvider.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var failOnce = new FailOnceRecordedPaymentSaveInterceptor(paymentId);
        var eventId = Guid.Empty;

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    CurrentUser(tenantId),
                    auditInterceptor,
                    transactionInterceptor,
                    failOnce
                )
            )
            {
                context.RecordedPayments.Add(
                    new RecordedPayment
                    {
                        Id = paymentId,
                        TenantId = tenantId,
                        PaymentNumber = $"PAY-{Guid.NewGuid():N}",
                        CurrencyCode = "USD",
                        Amount = 100m,
                        AllocatedAmount = 0m,
                        Status = PaymentStatus.Recorded,
                        Method = PaymentMethod.Cash,
                        PayerContactId = Guid.NewGuid(),
                        RecordedAtUtc = DateTime.UtcNow,
                        RecordedByActorId = actorId,
                        IdempotencyKey = idempotencyKey,
                        Reason = failedSnapshot,
                    }
                );

                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    context.SaveChangesAsync()
                );
                var pendingAudit = Assert.Single(context.OutboxMessages.Local, message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                    && message.Content.Contains(paymentId.ToString("D"), StringComparison.Ordinal)
                );
                eventId = pendingAudit.Id;

                var payment = Assert.Single(context.RecordedPayments.Local);
                payment.Reason = retriedSnapshot;
                await context.SaveChangesAsync();
            }

            await using var verification = CreateContext(connectionString, CurrentUser(tenantId));
            var paymentRow = await verification
                .RecordedPayments.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == paymentId);
            Assert.Equal(retriedSnapshot, paymentRow.Reason);

            var auditMessages = await verification
                .OutboxMessages.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                    && message.Content.Contains(paymentId.ToString("D"))
                )
                .ToListAsync();
            var committedAudit = Assert.Single(auditMessages);
            Assert.Equal(eventId, committedAudit.Id);
            Assert.Contains(retriedSnapshot, committedAudit.Content, StringComparison.Ordinal);
            Assert.DoesNotContain(failedSnapshot, committedAudit.Content, StringComparison.Ordinal);
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, CurrentUser(tenantId));
            await cleanup
                .OutboxMessages.IgnoreQueryFilters()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                    && message.Content.Contains(paymentId.ToString("D"))
                )
                .ExecuteDeleteAsync();
            await cleanup
                .RecordedPayments.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == paymentId)
                .ExecuteDeleteAsync();
        }
    }

    [PostgreSqlScratchFact]
    public async Task Refund_AuditOutboxCommitsAndRollsBackWithBusinessMutation()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var idempotencyKey = $"pg-refund-audit-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, RefundUser(tenantId)))
            await migrationContext.Database.MigrateAsync();
        await InitializeOutboxTablesAsync(connectionString, tenantId);

        var auditServices = new ServiceCollection();
        auditServices.AddScoped<ICurrentUser>(_ => RefundUser(tenantId));
        using var auditProvider = auditServices.BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            auditProvider.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);

        try
        {
            await using (var seedContext = CreateContext(connectionString, RefundUser(tenantId)))
            {
                seedContext.RecordedPayments.Add(
                    new RecordedPayment
                    {
                        Id = paymentId,
                        TenantId = tenantId,
                        PaymentNumber = $"PAY-{Guid.NewGuid():N}",
                        CurrencyCode = "USD",
                        Amount = 100m,
                        AllocatedAmount = 100m,
                        Status = PaymentStatus.Allocated,
                        Method = PaymentMethod.Cash,
                        PayerContactId = payerId,
                        RecordedAtUtc = DateTime.UtcNow,
                        RecordedByActorId = Guid.NewGuid(),
                        IdempotencyKey = $"pg-refund-audit-origin-{Guid.NewGuid():N}",
                    }
                );
                seedContext.CustomerInvoices.Add(
                    new CustomerInvoice
                    {
                        Id = invoiceId,
                        TenantId = tenantId,
                        InvoiceNumber = $"INV-{Guid.NewGuid():N}",
                        CustomerContactId = customerId,
                        PayerContactId = payerId,
                        CurrencyCode = "USD",
                        SubtotalAmount = 100m,
                        DiscountAmount = 0m,
                        TaxAmount = 0m,
                        TotalAmount = 100m,
                        PaidAmount = 100m,
                        Status = InvoiceStatus.Paid,
                        IssuedAtUtc = DateTime.UtcNow,
                    }
                );
                seedContext.PaymentAllocations.Add(
                    new PaymentAllocation
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PaymentId = paymentId,
                        InvoiceId = invoiceId,
                        Amount = 100m,
                        AllocatedAtUtc = DateTime.UtcNow,
                        IdempotencyKey = $"pg-refund-audit-allocation-{Guid.NewGuid():N}",
                    }
                );
                await seedContext.SaveChangesAsync();
            }

            await using (
                var rollbackContext = CreateContext(
                    connectionString,
                    RefundUser(tenantId),
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            await using (var transaction = await rollbackContext.Database.BeginTransactionAsync())
            {
                var result = await BuildRefundHandler(rollbackContext, RefundUser(tenantId))
                    .Handle(
                        RefundCommand(paymentId, invoiceId, 40m, idempotencyKey),
                        CancellationToken.None
                    );
                Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);

                var stagedAuditCount = await FindRefundAuditMessagesAsync(
                    rollbackContext,
                    paymentId,
                    invoiceId
                );
                Assert.Equal(3, stagedAuditCount);

                await transaction.RollbackAsync();
            }

            await using (
                var verifyRollbackContext = CreateContext(connectionString, RefundUser(tenantId))
            )
            {
                Assert.Empty(
                    await verifyRollbackContext
                        .PaymentRefunds.IgnoreQueryFilters()
                        .AsNoTracking()
                        .Where(row =>
                            row.TenantId == tenantId && row.IdempotencyKey == idempotencyKey
                        )
                        .ToListAsync()
                );
                Assert.Equal(
                    0,
                    await FindRefundAuditMessagesAsync(verifyRollbackContext, paymentId, invoiceId)
                );
                var payment = await verifyRollbackContext
                    .RecordedPayments.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(row => row.TenantId == tenantId && row.Id == paymentId);
                var invoice = await verifyRollbackContext
                    .CustomerInvoices.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(row => row.TenantId == tenantId && row.Id == invoiceId);
                Assert.Equal(100m, payment.AllocatedAmount);
                Assert.Equal(100m, invoice.PaidAmount);
            }

            await using (
                var commitContext = CreateContext(
                    connectionString,
                    RefundUser(tenantId),
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            await using (var transaction = await commitContext.Database.BeginTransactionAsync())
            {
                var result = await BuildRefundHandler(commitContext, RefundUser(tenantId))
                    .Handle(
                        RefundCommand(paymentId, invoiceId, 40m, idempotencyKey),
                        CancellationToken.None
                    );
                Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
                await transaction.CommitAsync();
            }

            await using (
                var verifyCommitContext = CreateContext(connectionString, RefundUser(tenantId))
            )
            {
                Assert.Single(
                    await verifyCommitContext
                        .PaymentRefunds.IgnoreQueryFilters()
                        .AsNoTracking()
                        .Where(row =>
                            row.TenantId == tenantId && row.IdempotencyKey == idempotencyKey
                        )
                        .ToListAsync()
                );
                var auditMessages = await LoadRefundAuditMessagesAsync(
                    verifyCommitContext,
                    paymentId,
                    invoiceId
                );
                Assert.Equal(3, auditMessages.Count);
                var auditEvents = auditMessages
                    .Select(message => JsonDocument.Parse(message.Content))
                    .ToList();
                try
                {
                    Assert.Equal(
                        new[] { "CustomerInvoice", "PaymentRefund", "RecordedPayment" },
                        auditEvents
                            .Select(document =>
                                document
                                    .RootElement.GetProperty("auditLog")
                                    .GetProperty("entityType")
                                    .GetString()
                            )
                            .OrderBy(entityType => entityType, StringComparer.Ordinal)
                            .ToArray()
                    );
                    Assert.All(auditEvents, document =>
                        Assert.Equal(
                            tenantId.ToString("D"),
                            document
                                .RootElement.GetProperty("auditLog")
                                .GetProperty("tenantId")
                                .GetString()
                        )
                    );
                }
                finally
                {
                    foreach (var auditEvent in auditEvents)
                        auditEvent.Dispose();
                }
            }
        }
        finally
        {
            await RemoveRefundFixtureAsync(connectionString, tenantId, paymentId, invoiceId);
        }
    }

    private static RefundPaymentCommand RefundCommand(
        Guid paymentId,
        Guid invoiceId,
        decimal amount,
        string idempotencyKey
    ) =>
        new(
            paymentId.ToString("D"),
            invoiceId.ToString("D"),
            amount,
            idempotencyKey,
            "Synthetic audit transaction acceptance",
            "pg-refund-audit-acceptance"
        );

    private static async Task<List<OutboxMessage>> LoadRefundAuditMessagesAsync(
        PostgreSqlFinanceDbContext context,
        Guid paymentId,
        Guid invoiceId
    ) =>
        await context
            .OutboxMessages.AsNoTracking()
            .Where(message =>
                message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                && (
                    message.Content.Contains(paymentId.ToString("D"))
                    || message.Content.Contains(invoiceId.ToString("D"))
                )
            )
            .ToListAsync();

    private static async Task<int> FindRefundAuditMessagesAsync(
        PostgreSqlFinanceDbContext context,
        Guid paymentId,
        Guid invoiceId
    ) =>
        await context
            .OutboxMessages.AsNoTracking()
            .CountAsync(message =>
                message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                && (
                    message.Content.Contains(paymentId.ToString("D"))
                    || message.Content.Contains(invoiceId.ToString("D"))
                )
            );

    private static async Task InitializeOutboxTablesAsync(string connectionString, Guid tenantId)
    {
        var services = new ServiceCollection();
        services.AddScoped<FinanceDbContext>(_ =>
            CreateContext(connectionString, CurrentUser(tenantId))
        );
        using var serviceProvider = services.BuildServiceProvider();
        var initializer = new OutboxTableInitializer(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            new OutboxContextRegistry([new OutboxContextRegistration(typeof(FinanceDbContext))]),
            NullLogger<OutboxTableInitializer>.Instance
        );

        await initializer.StartAsync(CancellationToken.None);

        await using var verificationContext = CreateContext(
            connectionString,
            CurrentUser(tenantId)
        );
        _ = await verificationContext.InboxMessages.AsNoTracking().Take(1).CountAsync();
    }

    private static async Task<
        IReadOnlyList<Result<global::Finance.Application.DTOs.RecordedPaymentResponse>>
    > RacePaymentRequestsAsync(
        string connectionString,
        Guid tenantId,
        Guid payerId,
        string idempotencyKey,
        decimal amountA,
        decimal amountB
    )
    {
        var barrier = new BothSavesBarrier(expectedArrivals: 2);
        await using var contextA = CreateContext(connectionString, CurrentUser(tenantId), barrier);
        await using var contextB = CreateContext(connectionString, CurrentUser(tenantId), barrier);

        var handlerA = BuildHandler(contextA, tenantId, payerId);
        var handlerB = BuildHandler(contextB, tenantId, payerId);
        var commandA = Command(payerId, idempotencyKey, amountA);
        var commandB = Command(payerId, idempotencyKey, amountB);

        var taskA = handlerA.Handle(commandA, CancellationToken.None);
        var taskB = handlerB.Handle(commandB, CancellationToken.None);
        return await Task.WhenAll(taskA, taskB);
    }

    private static async Task<IReadOnlyList<Result<PaymentRefundResponse>>> RaceRefundRequestsAsync(
        string connectionString,
        Guid tenantId,
        Guid paymentId,
        Guid invoiceId,
        string idempotencyKey,
        decimal amountA,
        decimal amountB
    )
    {
        var barrier = new BothSavesBarrier(expectedArrivals: 2);
        var userA = RefundUser(tenantId);
        var userB = RefundUser(tenantId);
        await using var contextA = CreateContext(connectionString, userA, barrier);
        await using var contextB = CreateContext(connectionString, userB, barrier);
        var commandA = new RefundPaymentCommand(
            paymentId.ToString("D"),
            invoiceId.ToString("D"),
            amountA,
            idempotencyKey,
            "Synthetic refund acceptance",
            "pg-refund-acceptance"
        );
        var commandB = new RefundPaymentCommand(
            paymentId.ToString("D"),
            invoiceId.ToString("D"),
            amountB,
            idempotencyKey,
            "Synthetic refund acceptance",
            "pg-refund-acceptance"
        );
        return await Task.WhenAll(
            BuildRefundHandler(contextA, userA).Handle(commandA, CancellationToken.None),
            BuildRefundHandler(contextB, userB).Handle(commandB, CancellationToken.None)
        );
    }

    private static RefundPaymentCommandHandler BuildRefundHandler(
        PostgreSqlFinanceDbContext context,
        ICurrentUser currentUser
    )
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized");
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        return new RefundPaymentCommandHandler(
            new RecordedPaymentRepository(context),
            new CustomerInvoiceRepository(context),
            new PaymentAllocationRepository(context),
            new PaymentRefundRepository(context),
            new FinanceUnitOfWork(context),
            currentUser,
            new TestIdEncryptionService(),
            new FinanceOperationalScopeGuard(
                currentUser,
                Substitute.For<IFacilityResourceProfileReader>(),
                resolver
            ),
            localizer,
            NullLogger<RefundPaymentCommandHandler>.Instance
        );
    }

    private static FakeCurrentUser RefundUser(Guid tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("finance-postgresql-refund-acceptance")
            .ForTenant(tenantId)
            .WithPermissions("finance.refunds.approve");

    private static async Task RemoveRefundFixtureAsync(
        string connectionString,
        Guid tenantId,
        Guid paymentId,
        Guid invoiceId
    )
    {
        await using var context = CreateContext(connectionString, RefundUser(tenantId));
        await context
            .OutboxMessages.Where(message =>
                message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                && message.Content.Contains(tenantId.ToString("D"))
                && (
                    message.Content.Contains(paymentId.ToString("D"))
                    || message.Content.Contains(invoiceId.ToString("D"))
                )
            )
            .ExecuteDeleteAsync();
        await context
            .PaymentRefunds.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.RecordedPaymentId == paymentId)
            .ExecuteDeleteAsync();
        await context
            .PaymentAllocations.IgnoreQueryFilters()
            .Where(row =>
                row.TenantId == tenantId && row.PaymentId == paymentId && row.InvoiceId == invoiceId
            )
            .ExecuteDeleteAsync();
        await context
            .CustomerInvoices.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == invoiceId)
            .ExecuteDeleteAsync();
        await context
            .RecordedPayments.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == paymentId)
            .ExecuteDeleteAsync();
    }

    private static async Task RemoveRefundReplayAuthorizationFixturesAsync(string connectionString)
    {
        await using var context = CreateContext(connectionString, CurrentUser(Guid.Empty));
        var invoices = await context
            .CustomerInvoices.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(row => row.InvoiceNumber.StartsWith("INV-refund-revoked-permission-"))
            .Select(row => new { row.TenantId, row.Id })
            .ToArrayAsync();

        foreach (var invoice in invoices)
        {
            var payment = await context
                .RecordedPayments.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row =>
                    row.TenantId == invoice.TenantId
                    && row.PaymentNumber.StartsWith("PAY-refund-revoked-permission-")
                )
                .Select(row => new { row.TenantId, row.Id })
                .FirstOrDefaultAsync();
            if (payment is null)
                continue;

            await context
                .PaymentRefunds.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == payment.TenantId && row.RecordedPaymentId == payment.Id
                )
                .ExecuteDeleteAsync();
            await context
                .PaymentAllocations.IgnoreQueryFilters()
                .Where(row => row.TenantId == payment.TenantId && row.PaymentId == payment.Id)
                .ExecuteDeleteAsync();
            await context
                .CustomerInvoices.IgnoreQueryFilters()
                .Where(row => row.TenantId == invoice.TenantId && row.Id == invoice.Id)
                .ExecuteDeleteAsync();
            await context
                .RecordedPayments.IgnoreQueryFilters()
                .Where(row => row.TenantId == payment.TenantId && row.Id == payment.Id)
                .ExecuteDeleteAsync();
        }
    }

    private static async Task<
        Result<global::Finance.Application.DTOs.RecordedPaymentResponse>
    > HandlePaymentAsync(
        string connectionString,
        Guid tenantId,
        Guid payerId,
        string idempotencyKey,
        decimal amount
    )
    {
        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        return await BuildHandler(context, tenantId, payerId)
            .Handle(Command(payerId, idempotencyKey, amount), CancellationToken.None);
    }

    private static RecordExternalPaymentCommandHandler BuildHandler(
        PostgreSqlFinanceDbContext context,
        Guid tenantId,
        Guid payerId,
        ICurrentUser? currentUserOverride = null
    )
    {
        var currentUser = currentUserOverride ?? CurrentUser(tenantId);
        var contacts = Substitute.For<IContactReader>();
        contacts
            .GetByIdAsync(tenantId, payerId, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    Result.Success(new ContactSummary(payerId, tenantId, "Synthetic payer"))
                )
            );

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized");

        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        return new RecordExternalPaymentCommandHandler(
            new RecordedPaymentRepository(context),
            new FinanceUnitOfWork(context),
            currentUser,
            new TestIdEncryptionService(),
            contacts,
            new FinanceOperationalScopeGuard(
                currentUser,
                Substitute.For<IFacilityResourceProfileReader>(),
                resolver
            ),
            localizer,
            NullLogger<RecordExternalPaymentCommandHandler>.Instance
        );
    }

    private static async Task<(Guid PaymentId, Guid InvoiceId)> SeedAllocationFixtureAsync(
        string connectionString,
        Guid tenantId,
        Guid customerId,
        Guid payerId,
        string suffix
    )
    {
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        context.RecordedPayments.Add(
            new RecordedPayment
            {
                Id = paymentId,
                TenantId = tenantId,
                PaymentNumber = $"PAY-{suffix}-{Guid.NewGuid():N}"[..48],
                CurrencyCode = "USD",
                Amount = 100m,
                AllocatedAmount = 0m,
                Method = PaymentMethod.Cash,
                PayerContactId = payerId,
                RecordedAtUtc = DateTime.UtcNow,
                RecordedByActorId = actorId,
                IdempotencyKey = $"origin-{Guid.NewGuid():N}",
            }
        );
        context.CustomerInvoices.Add(
            new CustomerInvoice
            {
                Id = invoiceId,
                TenantId = tenantId,
                InvoiceNumber = $"INV-{suffix}-{Guid.NewGuid():N}"[..48],
                CustomerContactId = customerId,
                PayerContactId = payerId,
                CurrencyCode = "USD",
                SubtotalAmount = 100m,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                TotalAmount = 100m,
                PaidAmount = 0m,
                IssuedAtUtc = DateTime.UtcNow,
            }
        );
        await context.SaveChangesAsync();

        return (paymentId, invoiceId);
    }

    private static async Task<
        IReadOnlyList<Result<PaymentAllocationResponse>>
    > RaceAllocationRequestsAsync(
        string connectionString,
        Guid tenantId,
        Guid paymentId,
        Guid invoiceId,
        string idempotencyKey,
        decimal amountA,
        decimal amountB
    )
    {
        var barrier = new BothSavesBarrier(expectedArrivals: 2);
        var userA = AllocationUser(tenantId);
        var userB = AllocationUser(tenantId);
        await using var contextA = CreateContext(connectionString, userA, barrier);
        await using var contextB = CreateContext(connectionString, userB, barrier);

        var handlerA = BuildAllocationHandler(contextA, userA);
        var handlerB = BuildAllocationHandler(contextB, userB);
        var commandA = new AllocatePaymentCommand(
            paymentId.ToString("D"),
            invoiceId.ToString("D"),
            amountA,
            idempotencyKey
        );
        var commandB = new AllocatePaymentCommand(
            paymentId.ToString("D"),
            invoiceId.ToString("D"),
            amountB,
            idempotencyKey
        );
        var taskA = handlerA.Handle(commandA, CancellationToken.None);
        var taskB = handlerB.Handle(commandB, CancellationToken.None);

        return await Task.WhenAll(taskA, taskB);
    }

    private static AllocatePaymentCommandHandler BuildAllocationHandler(
        PostgreSqlFinanceDbContext context,
        ICurrentUser currentUser
    )
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized");
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        return new AllocatePaymentCommandHandler(
            new RecordedPaymentRepository(context),
            new CustomerInvoiceRepository(context),
            new PaymentAllocationRepository(context),
            new FinanceUnitOfWork(context),
            currentUser,
            new TestIdEncryptionService(),
            new FinanceOperationalScopeGuard(
                currentUser,
                Substitute.For<IFacilityResourceProfileReader>(),
                resolver
            ),
            localizer,
            NullLogger<AllocatePaymentCommandHandler>.Instance
        );
    }

    private static MaterializeReservationReceivableHandler BuildMaterializeHandler(
        PostgreSqlFinanceDbContext context,
        IPriceSnapshotFinanceReader snapshotReader
    ) =>
        new(
            new CustomerInvoiceRepository(context),
            new CustomerInvoiceLineRepository(context),
            new FinanceUnitOfWork(context),
            snapshotReader,
            NullLogger<MaterializeReservationReceivableHandler>.Instance
        );

    private static FakeCurrentUser AllocationUser(Guid tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("finance-allocation-postgresql-acceptance")
            .ForTenant(tenantId)
            .WithPermissions("finance.payment-allocations.update");

    private static async Task RemoveAllocationFixtureAsync(
        string connectionString,
        Guid tenantId,
        Guid paymentId,
        Guid invoiceId
    )
    {
        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        await context
            .PaymentAllocations.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.PaymentId == paymentId)
            .ExecuteDeleteAsync();
        await context
            .CustomerInvoices.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == invoiceId)
            .ExecuteDeleteAsync();
        await context
            .RecordedPayments.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == paymentId)
            .ExecuteDeleteAsync();
    }

    private static async Task RemoveReceivableAsync(
        string connectionString,
        Guid tenantId,
        Guid reservationId,
        Guid eventId
    )
    {
        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        await context
            .InboxMessages.Where(message =>
                message.EventId == eventId
                && message.HandlerName == "finance.reservation-receivable.v1"
            )
            .ExecuteDeleteAsync();
        var invoiceIds = await context
            .CustomerInvoices.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
            .Select(row => row.Id)
            .ToArrayAsync();
        if (invoiceIds.Length > 0)
        {
            await context
                .CustomerInvoiceLines.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && invoiceIds.Contains(row.InvoiceId))
                .ExecuteDeleteAsync();
            await context
                .CustomerInvoices.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && invoiceIds.Contains(row.Id))
                .ExecuteDeleteAsync();
        }
    }

    private static RecordExternalPaymentCommand Command(Guid payerId, string key, decimal amount) =>
        new(
            payerId.ToString("D"),
            null,
            null,
            null,
            PaymentMethod.Cash,
            "USD",
            amount,
            key,
            "test-reference",
            "test-reason"
        );

    private static FakeCurrentUser CurrentUser(Guid tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("finance-postgresql-acceptance")
            .ForTenant(tenantId)
            .WithPermissions("finance.payments.create");

    private static PostgreSqlFinanceDbContext CreateContext(
        string connectionString,
        ICurrentUser currentUser,
        params IInterceptor[] interceptors
    )
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlFinanceDbContext>().UseNpgsql(
            connectionString
        );
        optionsBuilder.AddInterceptors(interceptors);

        return new PostgreSqlFinanceDbContext(
            optionsBuilder.Options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = connectionString },
            currentUser
        );
    }

    private static LegacySchemaFinanceDbContext CreateContextInSchema(
        string connectionString,
        ICurrentUser currentUser,
        string schema
    )
    {
        var options = new DbContextOptionsBuilder<LegacySchemaFinanceDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new LegacySchemaFinanceDbContext(
            options,
            new DatabaseOptions
            {
                Provider = "PostgreSql",
                ConnectionString = connectionString,
                Modules = { ["Finance"] = new ModuleDatabaseOptions { Schema = schema } },
            },
            currentUser
        );
    }

    private sealed class LegacySchemaFinanceDbContext : FinanceDbContext
    {
        public LegacySchemaFinanceDbContext(
            DbContextOptions<LegacySchemaFinanceDbContext> options,
            DatabaseOptions databaseOptions,
            ICurrentUser? currentUser = null
        )
            : base(options, databaseOptions, currentUser) { }
    }

    private static async Task RemoveTestPaymentAsync(
        string connectionString,
        Guid tenantId,
        string key
    )
    {
        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        await context
            .RecordedPayments.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.IdempotencyKey == key)
            .ExecuteDeleteAsync();
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved disposable PostgreSQL scratch database."
            );
        }

        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback =
            string.Equals(builder.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(builder.Host, out var address) && IPAddress.IsLoopback(address));
        var explicitlyApprovedHost = Environment.GetEnvironmentVariable(
            ApprovedDevelopmentHostVariable
        );
        var isAllowlistedDevelopmentHost =
            !string.IsNullOrWhiteSpace(explicitlyApprovedHost)
            && string.Equals(
                builder.Host,
                explicitlyApprovedHost,
                StringComparison.OrdinalIgnoreCase
            );
        if (
            (!isLoopback && !isAllowlistedDevelopmentHost)
            || !string.Equals(builder.Database, ApprovedDatabase, StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                "Finance acceptance requires the exact approved scratch database on loopback or an explicitly allowlisted development host."
            );
        }

        return connectionString;
    }

    private sealed class TestDomainEventPublisher(
        Func<IDomainEvent, CancellationToken, Task> publishAsync
    ) : IDomainEventPublisher
    {
        public Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default)
            where TEvent : IDomainEvent => publishAsync(domainEvent, ct);

        public async Task PublishAllAsync(
            IEnumerable<IDomainEvent> domainEvents,
            CancellationToken ct = default
        )
        {
            foreach (var domainEvent in domainEvents)
                await publishAsync(domainEvent, ct);
        }
    }

    private sealed class NoOpEventBus : IEventBus
    {
        public Task PublishAsync<TEvent>(
            TEvent integrationEvent,
            CancellationToken cancellationToken = default
        )
            where TEvent : IIntegrationEvent => Task.CompletedTask;

        public Task PublishAsync(
            IIntegrationEvent integrationEvent,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;
    }

    private sealed class BothSavesBarrier(int expectedArrivals) : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothArrived = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _arrivals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (Interlocked.Increment(ref _arrivals) == expectedArrivals)
            {
                _bothArrived.TrySetResult();
            }

            await _bothArrived.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    private sealed class FailOnceRecordedPaymentSaveInterceptor(Guid paymentId)
        : SaveChangesInterceptor
    {
        private int _hasFailed;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var isTargetPaymentAdded =
                eventData
                    .Context?.ChangeTracker.Entries<RecordedPayment>()
                    .Any(entry => entry.State == EntityState.Added && entry.Entity.Id == paymentId)
                == true;

            if (isTargetPaymentAdded && Interlocked.Exchange(ref _hasFailed, 1) == 0)
                throw new InvalidOperationException(
                    "Synthetic failed Finance save before database commit."
                );

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class ThrowOnceAfterPaymentCommitInterceptor(string idempotencyKey)
        : SaveChangesInterceptor
    {
        private int _hasThrown;

        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData,
            int result,
            CancellationToken cancellationToken = default
        )
        {
            var savedTargetPayment =
                eventData
                    .Context?.ChangeTracker.Entries<RecordedPayment>()
                    .Any(entry => entry.Entity.IdempotencyKey == idempotencyKey) == true;

            if (savedTargetPayment && Interlocked.Exchange(ref _hasThrown, 1) == 0)
                throw new InvalidOperationException(
                    "Synthetic acknowledgment loss after Finance save completed."
                );

            return base.SavedChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class TestIdEncryptionService : IIdEncryptionService
    {
        public string Encrypt(Guid id) => id.ToString("D");

        public Guid Decrypt(string encryptedId) => Guid.Parse(encryptedId);

        public Guid? TryDecrypt(string encryptedId) =>
            Guid.TryParse(encryptedId, out var id) ? id : null;

        public string EncryptInt(int id) =>
            id.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public int DecryptInt(string encryptedId) =>
            int.Parse(encryptedId, System.Globalization.CultureInfo.InvariantCulture);

        public string EncryptString(string plainText) => plainText;

        public string DecryptString(string encryptedText) => encryptedText;
    }
}

public sealed class PostgreSqlScratchFactAttribute : FactAttribute
{
    public PostgreSqlScratchFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    FinancePostgreSqlAcceptanceTests.ConnectionVariable
                )
            )
        )
            Skip =
                $"Set {FinancePostgreSqlAcceptanceTests.ConnectionVariable} to run against the approved disposable PostgreSQL scratch database.";
    }
}
