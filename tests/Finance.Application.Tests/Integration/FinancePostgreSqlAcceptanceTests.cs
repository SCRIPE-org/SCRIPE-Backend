using System.Net;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.EventHandlers;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>
/// PostgreSQL-only proof for Finance payment idempotency. This test is opt-in through the
/// already-approved loopback scratch connection and never starts Testcontainers or reads the
/// development database directly.
/// </summary>
public sealed class FinancePostgreSqlAcceptanceTests
{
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

        var @event = new ReservationCommercialSnapshotBoundEvent(
            tenantId, reservationId, snapshotId, resourceId, profileId, customerId, payerId);
        var eventId = @event.EventId;
        var snapshotReader = Substitute.For<IPriceSnapshotFinanceReader>();
        snapshotReader.GetConfirmedDetailAsync(tenantId, snapshotId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ConfirmedPriceSnapshotDetail(
                new ConfirmedPriceSnapshotSummary(
                    snapshotId, tenantId, reservationId, resourceId, payerId, "USD", 108m, IsBound: true),
                SubtotalAmount: 100m,
                DiscountAmount: 0m,
                TaxAmount: 8m,
                RoundingAdjustment: 0m,
                Lines:
                [
                    new ConfirmedPriceSnapshotLine(
                        Guid.NewGuid(), "Synthetic reservation charge", CommercialSnapshotLineKind.Charge, 108m, 1),
                ])));

        try
        {
            var barrier = new BothSavesBarrier(expectedArrivals: 2);
            var userA = CurrentUser(tenantId);
            var userB = CurrentUser(tenantId);
            await using (var firstDeliveryContext = CreateContext(connectionString, userA, barrier))
            await using (var secondDeliveryContext = CreateContext(connectionString, userB, barrier))
            {
                var firstDelivery = BuildMaterializeHandler(firstDeliveryContext, snapshotReader).Handle(
                    new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(@event),
                    CancellationToken.None);
                var concurrentDelivery = BuildMaterializeHandler(secondDeliveryContext, snapshotReader).Handle(
                    new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(@event),
                    CancellationToken.None);

                await Assert.ThrowsAnyAsync<DbUpdateException>(() => Task.WhenAll(firstDelivery, concurrentDelivery));
                (firstDelivery.IsCompletedSuccessfully ^ concurrentDelivery.IsCompletedSuccessfully).Should().BeTrue();
                (firstDelivery.IsFaulted ^ concurrentDelivery.IsFaulted).Should().BeTrue();
            }

            await using (var redeliveryContext = CreateContext(connectionString, CurrentUser(tenantId)))
            {
                var handler = BuildMaterializeHandler(redeliveryContext, snapshotReader);
                await handler.Handle(
                    new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(@event),
                    CancellationToken.None);
            }

            @event.EventId.Should().Be(eventId);
            await snapshotReader.Received(2).GetConfirmedDetailAsync(
                tenantId, snapshotId, Arg.Any<CancellationToken>());

            await using var verificationContext = CreateContext(connectionString, CurrentUser(tenantId));
            var invoices = await verificationContext.CustomerInvoices.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ToListAsync();
            invoices.Should().ContainSingle();
            invoices[0].TotalAmount.Should().Be(108m);
            invoices[0].PriceSnapshotId.Should().Be(snapshotId);

            var lines = await verificationContext.CustomerInvoiceLines.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.InvoiceId == invoices[0].Id)
                .ToListAsync();
            lines.Should().ContainSingle();
            lines[0].TotalAmount.Should().Be(108m);
        }
        finally
        {
            await RemoveReceivableAsync(connectionString, tenantId, reservationId);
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
                connectionString, tenantId, customerId, payerId, "same-payload");
            changedPayloadFixture = await SeedAllocationFixtureAsync(
                connectionString, tenantId, customerId, payerId, "changed-payload");

            var samePayloadResults = await RaceAllocationRequestsAsync(
                connectionString,
                tenantId,
                samePayloadFixture.Value.PaymentId,
                samePayloadFixture.Value.InvoiceId,
                samePayloadKey,
                amountA: 40m,
                amountB: 40m);

            samePayloadResults.Count(result => result.IsSuccess).Should().Be(2);
            samePayloadResults.Count(result => result.IsSuccess && result.Value.WasIdempotentReplay)
                .Should().Be(1);

            var changedPayloadResults = await RaceAllocationRequestsAsync(
                connectionString,
                tenantId,
                changedPayloadFixture.Value.PaymentId,
                changedPayloadFixture.Value.InvoiceId,
                changedPayloadKey,
                amountA: 25m,
                amountB: 30m);

            changedPayloadResults.Count(result => result.IsSuccess).Should().Be(1);
            var conflict = changedPayloadResults.Single(result => result.IsFailure);
            conflict.Error.Code.Should().Be(ErrorCodes.OperationConflict);

            await using var verifyContext = CreateContext(connectionString, CurrentUser(tenantId));
            var allocations = await verifyContext.PaymentAllocations.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.TenantId == tenantId &&
                              (row.IdempotencyKey == samePayloadKey || row.IdempotencyKey == changedPayloadKey))
                .ToListAsync();
            allocations.Should().HaveCount(2);
            allocations.Single(row => row.IdempotencyKey == samePayloadKey).Amount.Should().Be(40m);

            var changedWinner = allocations.Single(row => row.IdempotencyKey == changedPayloadKey);
            changedWinner.Amount.Should().BeOneOf(25m, 30m);

            var changedPayment = await verifyContext.RecordedPayments.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(row => row.Id == changedPayloadFixture.Value.PaymentId);
            changedPayment.AllocatedAmount.Should().Be(changedWinner.Amount);
            var changedInvoice = await verifyContext.CustomerInvoices.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(row => row.Id == changedPayloadFixture.Value.InvoiceId);
            changedInvoice.PaidAmount.Should().Be(changedWinner.Amount);

            var persistedPayment = await verifyContext.RecordedPayments.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(row => row.Id == samePayloadFixture.Value.PaymentId);
            persistedPayment.AllocatedAmount.Should().Be(40m);
            var persistedInvoice = await verifyContext.CustomerInvoices.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(row => row.Id == samePayloadFixture.Value.InvoiceId);
            persistedInvoice.PaidAmount.Should().Be(40m);
        }
        finally
        {
            if (samePayloadFixture.HasValue)
                await RemoveAllocationFixtureAsync(
                    connectionString, tenantId, samePayloadFixture.Value.PaymentId, samePayloadFixture.Value.InvoiceId);
            if (changedPayloadFixture.HasValue)
                await RemoveAllocationFixtureAsync(
                    connectionString, tenantId, changedPayloadFixture.Value.PaymentId, changedPayloadFixture.Value.InvoiceId);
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
                amountB: 75m);

            samePayloadResults.Count(result => result.IsSuccess).Should().Be(2);
            samePayloadResults.Count(result => result.IsSuccess && result.Value.WasIdempotentReplay)
                .Should().Be(1);

            var changedPayloadResults = await RacePaymentRequestsAsync(
                connectionString,
                tenantId,
                payerId,
                changedPayloadKey,
                amountA: 80m,
                amountB: 81m);

            changedPayloadResults.Count(result => result.IsSuccess).Should().Be(1);
            var conflict = changedPayloadResults.Single(result => result.IsFailure);
            conflict.Error.Code.Should().Be(ErrorCodes.OperationConflict);

            await using var verifyContext = CreateContext(connectionString, CurrentUser(tenantId));
            var rows = await verifyContext.RecordedPayments.IgnoreQueryFilters()
                .Where(payment => payment.IdempotencyKey == samePayloadKey ||
                                  payment.IdempotencyKey == changedPayloadKey)
                .ToListAsync();
            rows.Should().HaveCount(2);
            rows.Single(payment => payment.IdempotencyKey == samePayloadKey).Amount.Should().Be(75m);
            rows.Single(payment => payment.IdempotencyKey == changedPayloadKey).Amount
                .Should().BeOneOf(80m, 81m);

            var replay = await HandlePaymentAsync(
                connectionString, tenantId, payerId, samePayloadKey, 75m);
            replay.IsSuccess.Should().BeTrue();
            replay.Value.WasIdempotentReplay.Should().BeTrue();

            var changedRetry = await HandlePaymentAsync(
                connectionString, tenantId, payerId, samePayloadKey, 76m);
            changedRetry.IsFailure.Should().BeTrue();
            changedRetry.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        }
        finally
        {
            await RemoveTestPaymentAsync(connectionString, tenantId, samePayloadKey);
            await RemoveTestPaymentAsync(connectionString, tenantId, changedPayloadKey);
        }
    }

    private static async Task<IReadOnlyList<Result<global::Finance.Application.DTOs.RecordedPaymentResponse>>>
        RacePaymentRequestsAsync(
            string connectionString,
            Guid tenantId,
            Guid payerId,
            string idempotencyKey,
            decimal amountA,
            decimal amountB)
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

    private static async Task<Result<global::Finance.Application.DTOs.RecordedPaymentResponse>> HandlePaymentAsync(
        string connectionString,
        Guid tenantId,
        Guid payerId,
        string idempotencyKey,
        decimal amount)
    {
        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        return await BuildHandler(context, tenantId, payerId)
            .Handle(Command(payerId, idempotencyKey, amount), CancellationToken.None);
    }

    private static RecordExternalPaymentCommandHandler BuildHandler(
        PostgreSqlFinanceDbContext context,
        Guid tenantId,
        Guid payerId)
    {
        var currentUser = CurrentUser(tenantId);
        var parties = Substitute.For<IPartyReader>();
        parties.GetByIdAsync(tenantId, payerId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success(new PartySummary(payerId, tenantId, "Synthetic payer"))));

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized");

        return new RecordExternalPaymentCommandHandler(
            new RecordedPaymentRepository(context),
            new FinanceUnitOfWork(context),
            currentUser,
            new TestIdEncryptionService(),
            parties,
            new FinanceOperationalScopeGuard(
                currentUser,
                Substitute.For<IFacilityResourceProfileReader>(),
                Substitute.For<IOperationalScopeAccessResolver>()),
            localizer,
            NullLogger<RecordExternalPaymentCommandHandler>.Instance);
    }

    private static async Task<(Guid PaymentId, Guid InvoiceId)> SeedAllocationFixtureAsync(
        string connectionString,
        Guid tenantId,
        Guid customerId,
        Guid payerId,
        string suffix)
    {
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        context.RecordedPayments.Add(new RecordedPayment
        {
            Id = paymentId,
            TenantId = tenantId,
            PaymentNumber = $"PAY-{suffix}-{Guid.NewGuid():N}"[..48],
            CurrencyCode = "USD",
            Amount = 100m,
            AllocatedAmount = 0m,
            Method = PaymentMethod.Cash,
            PayerPartyId = payerId,
            RecordedAtUtc = DateTime.UtcNow,
            RecordedByActorId = actorId,
            IdempotencyKey = $"origin-{Guid.NewGuid():N}",
        });
        context.CustomerInvoices.Add(new CustomerInvoice
        {
            Id = invoiceId,
            TenantId = tenantId,
            InvoiceNumber = $"INV-{suffix}-{Guid.NewGuid():N}"[..48],
            CustomerPartyId = customerId,
            PayerPartyId = payerId,
            CurrencyCode = "USD",
            SubtotalAmount = 100m,
            DiscountAmount = 0m,
            TaxAmount = 0m,
            TotalAmount = 100m,
            PaidAmount = 0m,
            IssuedAtUtc = DateTime.UtcNow,
        });
        await context.SaveChangesAsync();

        return (paymentId, invoiceId);
    }

    private static async Task<IReadOnlyList<Result<PaymentAllocationResponse>>> RaceAllocationRequestsAsync(
        string connectionString,
        Guid tenantId,
        Guid paymentId,
        Guid invoiceId,
        string idempotencyKey,
        decimal amountA,
        decimal amountB)
    {
        var barrier = new BothSavesBarrier(expectedArrivals: 2);
        var userA = AllocationUser(tenantId);
        var userB = AllocationUser(tenantId);
        await using var contextA = CreateContext(connectionString, userA, barrier);
        await using var contextB = CreateContext(connectionString, userB, barrier);

        var handlerA = BuildAllocationHandler(contextA, userA);
        var handlerB = BuildAllocationHandler(contextB, userB);
        var commandA = new AllocatePaymentCommand(paymentId.ToString("D"), invoiceId.ToString("D"), amountA, idempotencyKey);
        var commandB = new AllocatePaymentCommand(paymentId.ToString("D"), invoiceId.ToString("D"), amountB, idempotencyKey);
        var taskA = handlerA.Handle(commandA, CancellationToken.None);
        var taskB = handlerB.Handle(commandB, CancellationToken.None);

        return await Task.WhenAll(taskA, taskB);
    }

    private static AllocatePaymentCommandHandler BuildAllocationHandler(
        PostgreSqlFinanceDbContext context,
        ICurrentUser currentUser)
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized");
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
                Substitute.For<IOperationalScopeAccessResolver>()),
            localizer,
            NullLogger<AllocatePaymentCommandHandler>.Instance);
    }

    private static MaterializeReservationReceivableHandler BuildMaterializeHandler(
        PostgreSqlFinanceDbContext context,
        IPriceSnapshotFinanceReader snapshotReader) =>
        new(
            new CustomerInvoiceRepository(context),
            new CustomerInvoiceLineRepository(context),
            new FinanceUnitOfWork(context),
            snapshotReader,
            NullLogger<MaterializeReservationReceivableHandler>.Instance);

    private static FakeCurrentUser AllocationUser(Guid tenantId) =>
        FakeCurrentUser.Authenticated()
            .WithUsername("finance-allocation-postgresql-acceptance")
            .ForTenant(tenantId)
            .WithPermissions("finance.payment-allocations.update");

    private static async Task RemoveAllocationFixtureAsync(
        string connectionString,
        Guid tenantId,
        Guid paymentId,
        Guid invoiceId)
    {
        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        await context.PaymentAllocations.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.PaymentId == paymentId)
            .ExecuteDeleteAsync();
        await context.CustomerInvoices.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == invoiceId)
            .ExecuteDeleteAsync();
        await context.RecordedPayments.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == paymentId)
            .ExecuteDeleteAsync();
    }

    private static async Task RemoveReceivableAsync(
        string connectionString,
        Guid tenantId,
        Guid reservationId)
    {
        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        var invoiceIds = await context.CustomerInvoices.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
            .Select(row => row.Id)
            .ToArrayAsync();
        if (invoiceIds.Length > 0)
        {
            await context.CustomerInvoiceLines.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && invoiceIds.Contains(row.InvoiceId))
                .ExecuteDeleteAsync();
            await context.CustomerInvoices.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && invoiceIds.Contains(row.Id))
                .ExecuteDeleteAsync();
        }
    }

    private static RecordExternalPaymentCommand Command(Guid payerId, string key, decimal amount) => new(
        payerId.ToString("D"), null, null, null, PaymentMethod.Cash, "USD", amount, key, "test-reference", "test-reason");

    private static FakeCurrentUser CurrentUser(Guid tenantId) =>
        FakeCurrentUser.Authenticated()
            .WithUsername("finance-postgresql-acceptance")
            .ForTenant(tenantId)
            .WithPermissions("finance.payments.create");

    private static PostgreSqlFinanceDbContext CreateContext(
        string connectionString,
        ICurrentUser currentUser,
        SaveChangesInterceptor? interceptor = null)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlFinanceDbContext>()
            .UseNpgsql(connectionString);
        if (interceptor is not null)
        {
            optionsBuilder.AddInterceptors(interceptor);
        }

        return new PostgreSqlFinanceDbContext(
            optionsBuilder.Options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = connectionString },
            currentUser);
    }

    private static async Task RemoveTestPaymentAsync(string connectionString, Guid tenantId, string key)
    {
        await using var context = CreateContext(connectionString, CurrentUser(tenantId));
        await context.RecordedPayments.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.IdempotencyKey == key)
            .ExecuteDeleteAsync();
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable("SCRIPE_API_TEST_POSTGRESQL");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Set SCRIPE_API_TEST_POSTGRESQL to the approved disposable PostgreSQL scratch database.");
        }

        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback = string.Equals(builder.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                         (IPAddress.TryParse(builder.Host, out var address) && IPAddress.IsLoopback(address));
        if (!isLoopback ||
            !builder.Database.StartsWith("SCRIPE_SHARED_SF_API_", StringComparison.Ordinal) ||
            !builder.Database.EndsWith("_TEST", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Finance acceptance requires an approved loopback SCRIPE_SHARED_SF_API_*_TEST database.");
        }

        return connectionString;
    }

    private sealed class BothSavesBarrier(int expectedArrivals) : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _arrivals) == expectedArrivals)
            {
                _bothArrived.TrySetResult();
            }

            await _bothArrived.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    private sealed class TestIdEncryptionService : IIdEncryptionService
    {
        public string Encrypt(Guid id) => id.ToString("D");
        public Guid Decrypt(string encryptedId) => Guid.Parse(encryptedId);
        public Guid? TryDecrypt(string encryptedId) => Guid.TryParse(encryptedId, out var id) ? id : null;
        public string EncryptInt(int id) => id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public int DecryptInt(string encryptedId) => int.Parse(encryptedId, System.Globalization.CultureInfo.InvariantCulture);
        public string EncryptString(string plainText) => plainText;
        public string DecryptString(string encryptedText) => encryptedText;
    }
}

public sealed class PostgreSqlScratchFactAttribute : FactAttribute
{
    public PostgreSqlScratchFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SCRIPE_API_TEST_POSTGRESQL")))
        {
            Skip = "Requires the explicitly configured disposable PostgreSQL scratch database.";
        }
    }
}
