using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Locking;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.EventHandlers;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>
/// Verifies Finance payment replay against the module's SQL Server migrations and provider.
/// </summary>
public sealed class FinanceSqlServerAcceptanceTests
{
    private const string ConnectionVariable = "SCRIPE_FINANCE_SQLSERVER_TEST";
    private static readonly string[] ApprovedDatabases =
    [
        "SCRIPE_SHARED_SF_FINANCE_SQLSERVER_STAGE227_TEST",
        "SCRIPE_SHARED_SF_FINANCE_SQLSERVER_STAGE231_TEST",
        "SCRIPE_SHARED_SF_FINANCE_SQLSERVER_ACCEPTANCE_20261023_TEST",
    ];

    [SqlServerScratchFact]
    public async Task Outbox_receiver_failure_does_not_leak_tracked_changes_to_next_delivery()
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
        await InitializeOutboxTablesAsync(connectionString, tenantId);

        var services = new ServiceCollection();
        services.AddScoped<FinanceDbContext>(_ =>
            CreateContext(connectionString, CurrentUser(tenantId))
        );
        services.AddSingleton<Core.Application.Abstractions.IDistributedLock>(
            new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance)
        );
        services.AddScoped<Core.Application.Events.IEventBus, SqlServerNoOpEventBus>();
        services.AddScoped<IDomainEventPublisher>(provider =>
        {
            var receiverContext = provider.GetRequiredService<FinanceDbContext>();
            return new SqlServerTestDomainEventPublisher(
                async (domainEvent, ct) =>
                {
                    var delivered = Assert.IsType<ReservationCommercialSnapshotBoundEvent>(
                        domainEvent
                    );
                    receiverContext.OutboxMessages.Add(
                        new OutboxMessage
                        {
                            Id = effectIds[delivered.EventId],
                            Type = "synthetic-sqlserver-receiver-effect",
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
            new OutboxContextRegistration(typeof(FinanceDbContext)),
        ]);
        var processor = new OutboxProcessorJob(
            scopeFactory,
            registry,
            serviceProvider.GetRequiredService<Core.Application.Abstractions.IDistributedLock>(),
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
            Assert.Null(failed.ProcessedOn);
            Assert.Equal(1, failed.RetryCount);

            var successful = await verificationContext
                .OutboxMessages.AsNoTracking()
                .SingleAsync(message => message.Id == sourceIds[1]);
            Assert.NotNull(successful.ProcessedOn);
            Assert.Equal(0, successful.RetryCount);

            var persistedEffects = await verificationContext
                .OutboxMessages.AsNoTracking()
                .Where(message => effectIds.Values.Contains(message.Id))
                .Select(message => message.Id)
                .ToListAsync();
            Assert.Equal([effectIds[successfulEvent.EventId]], persistedEffects);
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

    [SqlServerScratchFact]
    public async Task MaterializeReceivable_RepeatedDeliveryCommitsOneInvoiceAndInboxReceipt()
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
                                "Synthetic SQL Server reservation charge",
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
            foreach (var _ in Enumerable.Range(0, 2))
            {
                await using var deliveryContext = CreateContext(
                    connectionString,
                    CurrentUser(tenantId)
                );
                await BuildMaterializeHandler(deliveryContext, snapshotReader)
                    .Handle(
                        new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(
                            @event
                        ),
                        CancellationToken.None
                    );
            }

            await using var verificationContext = CreateContext(
                connectionString,
                CurrentUser(tenantId)
            );
            var invoices = await verificationContext
                .CustomerInvoices.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ToListAsync();
            var invoice = Assert.Single(invoices);
            Assert.Equal(108m, invoice.TotalAmount);

            var lines = await verificationContext
                .CustomerInvoiceLines.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.InvoiceId == invoice.Id)
                .ToListAsync();
            Assert.Single(lines);
            Assert.Equal(108m, lines[0].TotalAmount);

            var receipts = await verificationContext
                .InboxMessages.AsNoTracking()
                .Where(message =>
                    message.EventId == @event.EventId
                    && message.HandlerName == "finance.reservation-receivable.v1"
                )
                .CountAsync();
            Assert.Equal(1, receipts);
            await snapshotReader
                .Received(1)
                .GetConfirmedDetailAsync(tenantId, snapshotId, Arg.Any<CancellationToken>());
        }
        finally
        {
            await RemoveReceivableAsync(connectionString, tenantId, reservationId, @event.EventId);
        }
    }

    [SqlServerScratchFact]
    public async Task RecordPayment_ConcurrentSameKeyReplaysOnceAndRejectsChangedPayload()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var intentKey = $"sqlserver-payment-{Guid.NewGuid():N}";
        var changedPayloadKey = $"sqlserver-payment-change-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        try
        {
            var barrier = new BothSavesBarrier(expectedArrivals: 2);
            await using var firstContext = CreateContext(
                connectionString,
                CurrentUser(tenantId),
                barrier
            );
            await using var secondContext = CreateContext(
                connectionString,
                CurrentUser(tenantId),
                barrier
            );
            var first = BuildHandler(firstContext, tenantId, payerId)
                .Handle(Command(payerId, intentKey, 75m), CancellationToken.None);
            var second = BuildHandler(secondContext, tenantId, payerId)
                .Handle(Command(payerId, intentKey, 75m), CancellationToken.None);

            var results = await Task.WhenAll(first, second);
            Assert.All(results, result =>
                Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null)
            );
            Assert.Single(results, result => result.Value.WasIdempotentReplay);

            var changedPayloadBarrier = new BothSavesBarrier(expectedArrivals: 2);
            await using var changedPayloadFirstContext = CreateContext(
                connectionString,
                CurrentUser(tenantId),
                changedPayloadBarrier
            );
            await using var changedPayloadSecondContext = CreateContext(
                connectionString,
                CurrentUser(tenantId),
                changedPayloadBarrier
            );
            var changedPayloadResults = await Task.WhenAll(
                BuildHandler(changedPayloadFirstContext, tenantId, payerId)
                    .Handle(Command(payerId, changedPayloadKey, 80m), CancellationToken.None),
                BuildHandler(changedPayloadSecondContext, tenantId, payerId)
                    .Handle(Command(payerId, changedPayloadKey, 81m), CancellationToken.None)
            );

            Assert.Single(changedPayloadResults, result => result.IsSuccess);
            var conflict = Assert.Single(changedPayloadResults, result => result.IsFailure);
            Assert.Equal(ErrorCodes.OperationConflict, conflict.Error.Code);

            await using (
                var verificationContext = CreateContext(connectionString, CurrentUser(tenantId))
            )
            {
                var persistedSameIntent = await verificationContext
                    .RecordedPayments.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(payment =>
                        payment.TenantId == tenantId && payment.IdempotencyKey == intentKey
                    )
                    .ToListAsync();
                var payment = Assert.Single(persistedSameIntent);
                Assert.Equal(75m, payment.Amount);

                var persistedChangedIntent = await verificationContext
                    .RecordedPayments.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(payment =>
                        payment.TenantId == tenantId && payment.IdempotencyKey == changedPayloadKey
                    )
                    .ToListAsync();
                Assert.Single(persistedChangedIntent);
                Assert.Contains(persistedChangedIntent[0].Amount, new[] { 80m, 81m });
            }
        }
        finally
        {
            await using var cleanupContext = CreateContext(connectionString, CurrentUser(tenantId));
            await cleanupContext
                .RecordedPayments.IgnoreQueryFilters()
                .Where(payment =>
                    payment.TenantId == tenantId
                    && (
                        payment.IdempotencyKey == intentKey
                        || payment.IdempotencyKey == changedPayloadKey
                    )
                )
                .ExecuteDeleteAsync();
        }
    }

    [SqlServerScratchFact]
    public async Task RecordPayment_ReplayRequiresCurrentPermissionAndDoesNotExposeTheStoredResult()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var idempotencyKey = $"revoked-permission-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (var createContext = CreateContext(connectionString, CurrentUser(tenantId)))
            {
                var created = await BuildHandler(createContext, tenantId, payerId)
                    .Handle(Command(payerId, idempotencyKey, 73m), CancellationToken.None);
                Assert.True(created.IsSuccess, created.IsFailure ? created.Error.Message : null);
                Assert.False(created.Value.WasIdempotentReplay);
            }

            var revokedUser = FakeCurrentUser
                .Authenticated()
                .WithUsername("finance-sqlserver-replay-permission-revoked")
                .ForTenant(tenantId);
            await using (var replayContext = CreateContext(connectionString, revokedUser))
            {
                var replay = await BuildHandler(replayContext, tenantId, payerId, revokedUser)
                    .Handle(Command(payerId, idempotencyKey, 73m), CancellationToken.None);

                Assert.True(replay.IsFailure);
                Assert.Equal(ErrorCodes.Forbidden, replay.Error.Code);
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
            var payment = Assert.Single(matchingPayments);
            Assert.Equal(73m, payment.Amount);
        }
        finally
        {
            await using var cleanupContext = CreateContext(connectionString, CurrentUser(tenantId));
            await cleanupContext
                .RecordedPayments.IgnoreQueryFilters()
                .Where(payment =>
                    payment.TenantId == tenantId && payment.IdempotencyKey == idempotencyKey
                )
                .ExecuteDeleteAsync();
        }
    }

    [SqlServerScratchFact]
    public async Task AllocatePayment_ConcurrentReplayAndChangedPayloadConflictAreAtomic()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var samePayloadKey = $"sqlserver-allocation-same-{Guid.NewGuid():N}";
        var changedPayloadKey = $"sqlserver-allocation-change-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, CurrentUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (var seedContext = CreateContext(connectionString, CurrentUser(tenantId)))
            {
                seedContext.RecordedPayments.Add(
                    new RecordedPayment
                    {
                        Id = paymentId,
                        TenantId = tenantId,
                        PaymentNumber = $"PAY-{Guid.NewGuid():N}",
                        CurrencyCode = "USD",
                        Amount = 100m,
                        AllocatedAmount = 0m,
                        Method = PaymentMethod.Cash,
                        PayerContactId = payerId,
                        RecordedAtUtc = DateTime.UtcNow,
                        RecordedByActorId = actorId,
                        IdempotencyKey = $"sqlserver-allocation-origin-{Guid.NewGuid():N}",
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
                        PaidAmount = 0m,
                        IssuedAtUtc = DateTime.UtcNow,
                    }
                );
                await seedContext.SaveChangesAsync();
            }

            var samePayloadResults = await RaceAllocationRequestsAsync(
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

            var changedPayloadResults = await RaceAllocationRequestsAsync(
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
                CurrentUser(tenantId)
            );
            var allocations = await verificationContext
                .PaymentAllocations.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(allocation =>
                    allocation.TenantId == tenantId
                    && (
                        allocation.IdempotencyKey == samePayloadKey
                        || allocation.IdempotencyKey == changedPayloadKey
                    )
                )
                .ToListAsync();
            Assert.Equal(2, allocations.Count);
            Assert.Equal(
                40m,
                allocations.Single(allocation => allocation.IdempotencyKey == samePayloadKey).Amount
            );
            var changedWinner = allocations.Single(allocation =>
                allocation.IdempotencyKey == changedPayloadKey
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
            Assert.Equal(40m + changedWinner.Amount, payment.AllocatedAmount);
            Assert.Equal(payment.AllocatedAmount, invoice.PaidAmount);
        }
        finally
        {
            await RemoveAllocationFixtureAsync(connectionString, tenantId, paymentId, invoiceId);
        }
    }

    [SqlServerScratchFact]
    public async Task Refund_ConcurrentReplayAndChangedPayloadConflictAreDurableAndAtomic()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var samePayloadKey = $"sqlserver-refund-same-{Guid.NewGuid():N}";
        var changedPayloadKey = $"sqlserver-refund-change-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, RefundUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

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
                        IdempotencyKey = $"sqlserver-refund-origin-{Guid.NewGuid():N}",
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
                        IdempotencyKey = $"sqlserver-refund-allocation-origin-{Guid.NewGuid():N}",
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

    [SqlServerScratchFact]
    public async Task Refund_AuditOutboxCommitsAndRollsBackWithBusinessMutation()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var idempotencyKey = $"sqlserver-refund-audit-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, RefundUser(tenantId)))
            await migrationContext.Database.MigrateAsync();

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
                        IdempotencyKey = $"sqlserver-refund-origin-{Guid.NewGuid():N}",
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
                        IdempotencyKey = $"sqlserver-refund-allocation-origin-{Guid.NewGuid():N}",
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
                        new RefundPaymentCommand(
                            paymentId.ToString("D"),
                            invoiceId.ToString("D"),
                            40m,
                            idempotencyKey,
                            "Synthetic audit transaction acceptance",
                            "sqlserver-refund-audit-acceptance"
                        ),
                        CancellationToken.None
                    );
                Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
                Assert.Equal(
                    3,
                    await FindRefundAuditMessagesAsync(rollbackContext, paymentId, invoiceId)
                );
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
                        new RefundPaymentCommand(
                            paymentId.ToString("D"),
                            invoiceId.ToString("D"),
                            40m,
                            idempotencyKey,
                            "Synthetic audit transaction acceptance",
                            "sqlserver-refund-audit-acceptance"
                        ),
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

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved disposable LocalDB database."
            );

        var builder = new SqlConnectionStringBuilder(connectionString);
        if (
            !builder.DataSource.Contains("(localdb)", StringComparison.OrdinalIgnoreCase)
            || !ApprovedDatabases.Contains(builder.InitialCatalog, StringComparer.Ordinal)
            || !builder.IntegratedSecurity
        )
        {
            throw new InvalidOperationException(
                $"{ConnectionVariable} must use LocalDB, integrated security, and an approved disposable Finance test database."
            );
        }

        return connectionString;
    }

    private static SqlServerFinanceDbContext CreateContext(
        string connectionString,
        ICurrentUser currentUser,
        params IInterceptor[] interceptors
    )
    {
        var optionsBuilder = new DbContextOptionsBuilder<SqlServerFinanceDbContext>().UseSqlServer(
            connectionString,
            provider =>
                provider.MigrationsAssembly(
                    typeof(SqlServerFinanceDbContext).Assembly.GetName().Name
                )
        );
        optionsBuilder.AddInterceptors(interceptors);

        return new SqlServerFinanceDbContext(
            optionsBuilder.Options,
            new DatabaseOptions { Provider = "SqlServer", ConnectionString = connectionString },
            currentUser
        );
    }

    private static async Task<
        IReadOnlyList<Core.Application.Common.Result<PaymentAllocationResponse>>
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

        var taskA = BuildAllocationHandler(contextA, userA)
            .Handle(
                new AllocatePaymentCommand(
                    paymentId.ToString("D"),
                    invoiceId.ToString("D"),
                    amountA,
                    idempotencyKey
                ),
                CancellationToken.None
            );
        var taskB = BuildAllocationHandler(contextB, userB)
            .Handle(
                new AllocatePaymentCommand(
                    paymentId.ToString("D"),
                    invoiceId.ToString("D"),
                    amountB,
                    idempotencyKey
                ),
                CancellationToken.None
            );
        return await Task.WhenAll(taskA, taskB);
    }

    private static AllocatePaymentCommandHandler BuildAllocationHandler(
        SqlServerFinanceDbContext context,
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

    private static FakeCurrentUser AllocationUser(Guid tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("finance-sqlserver-allocation-acceptance")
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
            "sqlserver-refund-acceptance"
        );
        var commandB = new RefundPaymentCommand(
            paymentId.ToString("D"),
            invoiceId.ToString("D"),
            amountB,
            idempotencyKey,
            "Synthetic refund acceptance",
            "sqlserver-refund-acceptance"
        );
        return await Task.WhenAll(
            BuildRefundHandler(contextA, userA).Handle(commandA, CancellationToken.None),
            BuildRefundHandler(contextB, userB).Handle(commandB, CancellationToken.None)
        );
    }

    private static RefundPaymentCommandHandler BuildRefundHandler(
        SqlServerFinanceDbContext context,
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
            .WithUsername("finance-sqlserver-refund-acceptance")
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

    private static async Task<List<OutboxMessage>> LoadRefundAuditMessagesAsync(
        SqlServerFinanceDbContext context,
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
        SqlServerFinanceDbContext context,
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

    private static RecordExternalPaymentCommandHandler BuildHandler(
        SqlServerFinanceDbContext context,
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

    private static MaterializeReservationReceivableHandler BuildMaterializeHandler(
        SqlServerFinanceDbContext context,
        IPriceSnapshotFinanceReader snapshotReader
    ) =>
        new(
            new CustomerInvoiceRepository(context),
            new CustomerInvoiceLineRepository(context),
            new FinanceUnitOfWork(context),
            snapshotReader,
            NullLogger<MaterializeReservationReceivableHandler>.Instance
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
        if (invoiceIds.Length == 0)
            return;

        await context
            .CustomerInvoiceLines.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && invoiceIds.Contains(row.InvoiceId))
            .ExecuteDeleteAsync();
        await context
            .CustomerInvoices.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && invoiceIds.Contains(row.Id))
            .ExecuteDeleteAsync();
    }

    private sealed class SqlServerTestDomainEventPublisher(
        Func<IDomainEvent, CancellationToken, Task> publish
    ) : IDomainEventPublisher
    {
        public Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default)
            where TEvent : IDomainEvent => publish(domainEvent, ct);

        public Task PublishAllAsync(
            IEnumerable<IDomainEvent> domainEvents,
            CancellationToken ct = default
        ) => Task.WhenAll(domainEvents.Select(domainEvent => publish(domainEvent, ct)));
    }

    private sealed class SqlServerNoOpEventBus : Core.Application.Events.IEventBus
    {
        public Task PublishAsync<TEvent>(
            TEvent integrationEvent,
            CancellationToken cancellationToken = default
        )
            where TEvent : Core.Application.Events.IIntegrationEvent => Task.CompletedTask;

        public Task PublishAsync(
            Core.Application.Events.IIntegrationEvent integrationEvent,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;
    }

    private static RecordExternalPaymentCommand Command(
        Guid payerId,
        string idempotencyKey,
        decimal amount
    ) =>
        new(
            payerId.ToString("D"),
            null,
            null,
            null,
            PaymentMethod.Cash,
            "USD",
            amount,
            idempotencyKey,
            "sql-server-acceptance",
            "synthetic acceptance payment"
        );

    private static FakeCurrentUser CurrentUser(Guid tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("finance-sqlserver-acceptance")
            .ForTenant(tenantId)
            .WithPermissions("finance.payments.create");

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
                _bothArrived.TrySetResult();

            await _bothArrived.Task.WaitAsync(cancellationToken);
            return result;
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

public sealed class SqlServerScratchFactAttribute : FactAttribute
{
    public SqlServerScratchFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("SCRIPE_FINANCE_SQLSERVER_TEST")
            )
        )
            Skip =
                "Requires the explicitly configured disposable SQL Server LocalDB scratch database.";
    }
}
