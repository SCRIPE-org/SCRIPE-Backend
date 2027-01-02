using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Payment;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>Only durable owner state survives the simulated commission worker restart.</summary>
public sealed class CommissionChargeRecoveryTests
{
    [Theory]
    [InlineData(false, CommissionChargeAttemptStatus.RequiresReview)]
    [InlineData(true, CommissionChargeAttemptStatus.Charging)]
    public async Task RestartReconcilesOriginalOrderWithoutAnotherCharge(
        bool interrupted,
        CommissionChargeAttemptStatus expectedStatus
    )
    {
        var file = Path.GetTempFileName();
        try
        {
            var invoiceId = Guid.NewGuid();
            var first = Substitute.For<IPaymobRecurringChargeClient>();
            first.CreateOrderAsync(10555L, "KWD", Arg.Any<string>()).Returns(7654321L);
            first.CreatePaymentKeyAsync(7654321L, 10555L, "KWD").Returns("test-key");
            first
                .ChargeTokenAsync("test-card", "test-key")
                .Returns(_ =>
                    interrupted
                        ? Task.FromException<PaymobChargeResult>(new OperationCanceledException())
                        : Task.FromResult(
                            new PaymobChargeResult(PaymobChargeOutcome.Unknown, null, "unknown")
                        )
                );

            await using (var db = Open(file))
            {
                await db.Database.EnsureCreatedAsync();
                await SeedAsync(db, invoiceId);
                var processor = Processor(db, first);
                if (interrupted)
                    await Assert.ThrowsAsync<OperationCanceledException>(() =>
                        processor.ProcessAsync(invoiceId)
                    );
                else
                    Assert.Equal(
                        CommissionChargeProcessingStatus.AwaitingReconciliation,
                        (await processor.ProcessAsync(invoiceId)).Status
                    );
            }
            await first.Received(1).ChargeTokenAsync("test-card", "test-key");

            var recovery = Substitute.For<IPaymobRecurringChargeClient>();
            recovery
                .GetOrderStatusAsync(7654321L, 10555L, "KWD")
                .Returns(
                    new PaymobOrderStatus(PaymobOrderState.Succeeded, "paid-transaction", null)
                );
            await using (var db = Open(file))
            {
                var attempt = await db
                    .CommissionChargeAttempts.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync();
                Assert.Equal(expectedStatus, attempt.Status);
                Assert.Equal("7654321", attempt.GatewayOrderId);
                Assert.Equal($"scripe-commission-{invoiceId:N}-1", attempt.IdempotencyKey);
                var result = await Processor(db, recovery).ProcessAsync(invoiceId);
                Assert.Equal(CommissionChargeProcessingStatus.Paid, result.Status);
                Assert.True(result.StateChanged);
            }

            await using (var db = Open(file))
            {
                var replay = await Processor(db, recovery).ProcessAsync(invoiceId);
                Assert.Equal(CommissionChargeProcessingStatus.Paid, replay.Status);
                Assert.False(replay.StateChanged);
                var settled = await db.CommissionChargeAttempts.IgnoreQueryFilters().SingleAsync();
                Assert.Equal(CommissionChargeAttemptStatus.Succeeded, settled.Status);
                Assert.Equal("paid-transaction", settled.GatewayTransactionId);
                Assert.Equal($"scripe-commission-{invoiceId:N}-1", settled.IdempotencyKey);
                Assert.Equal(
                    CommissionLedgerStatus.Paid,
                    (await db.CommissionLedgerEntries.IgnoreQueryFilters().SingleAsync()).Status
                );
            }

            await recovery.Received(1).GetOrderStatusAsync(7654321L, 10555L, "KWD");
            Assert.Single(recovery.ReceivedCalls());
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static PostgreSqlEntitlementsDbContext Open(string file)
    {
        var connection = new SqliteConnectionStringBuilder { DataSource = file, Pooling = false };
        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connection.ToString())
            .Options;
        return new PostgreSqlEntitlementsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" }
        );
    }

    private static CommissionChargeProcessor Processor(
        EntitlementsDbContext db,
        IPaymobRecurringChargeClient client
    )
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(_ => DateTime.UtcNow);
        var unit = new EntitlementsUnitOfWork(db);
        var gateway = new PaymobCommissionChargeGateway(
            client,
            unit,
            clock,
            NullLogger<PaymobCommissionChargeGateway>.Instance
        );
        return new CommissionChargeProcessor(
            new CommissionInvoiceRepository(db),
            new CommissionChargeAttemptRepository(db),
            new CommissionLedgerRepository(db),
            new SubscriptionRepository(db),
            [gateway],
            unit,
            clock,
            NullLogger<CommissionChargeProcessor>.Instance
        );
    }

    private static async Task SeedAsync(EntitlementsDbContext db, Guid invoiceId)
    {
        var tenantId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        var edition = new Edition
        {
            Id = Guid.NewGuid(),
            Name = "commission-test",
            GracePeriodDays = 7,
            CreatedAt = now,
        };
        db.Editions.Add(edition);
        db.TenantSubscriptions.Add(
            new TenantSubscription
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EditionId = edition.Id,
                Edition = edition,
                Type = SubscriptionType.Monthly,
                Status = SubscriptionStatus.Active,
                IsActive = true,
                StartDate = now.AddMonths(-1),
                EndDate = now.AddMonths(1),
                Currency = Currency.KWD,
                PaymentGateway = PaymentGatewayType.Paymob,
                GatewayCustomerId = "test-card",
                CreatedAt = now,
            }
        );
        db.CommissionInvoices.Add(
            new CommissionInvoice
            {
                Id = invoiceId,
                TenantId = tenantId,
                InvoiceNumber = "CINV-2026-00001",
                SequenceNumber = 1,
                PeriodStart = now.AddMonths(-1),
                PeriodEnd = now,
                TotalCommission = 10.555m,
                Currency = Currency.KWD,
                Status = CommissionInvoiceStatus.Pending,
                DueDate = now.AddDays(7),
                ChargeGateway = PaymentGatewayType.Paymob,
                CreatedAt = now,
            }
        );
        db.CommissionLedgerEntries.Add(
            new CommissionLedgerEntry
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CustomerAccountSubscriptionId = Guid.NewGuid(),
                CommissionInvoiceId = invoiceId,
                Gateway = PaymentGatewayType.Paymob,
                GatewayTransactionId = "user-payment-1",
                GrossAmount = 105.55m,
                CommissionRate = 0.10m,
                CommissionAmount = 10.555m,
                Currency = Currency.KWD,
                Status = CommissionLedgerStatus.Invoiced,
                CreatedAt = now,
            }
        );
        await db.SaveChangesAsync();
    }
}
