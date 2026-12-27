using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace API.UnitTests.Finance;

/// <summary>
/// Verifies allowlisted server-side sorting, tie-breaking, and unknown-key fallback in
/// <see cref="CustomerInvoiceRepository"/> and <see cref="RecordedPaymentRepository"/>.
/// </summary>
public sealed class FinanceRepositorySortingTests
{
    [Fact]
    public async Task CustomerInvoiceRepository_SupportsAscDescTieBreakAndInvalidFallback()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var options = new DbContextOptionsBuilder<SqlServerFinanceDbContext>()
            .UseInMemoryDatabase($"finance-inv-sort-{Guid.NewGuid():N}")
            .Options;

        await using var db = new SqlServerFinanceDbContext(
            options,
            new DatabaseOptions(),
            currentUser
        );

        var idLow = new Guid("00000000-0000-0000-0000-000000000001");
        var idHigh = new Guid("00000000-0000-0000-0000-000000000002");
        var idThird = new Guid("00000000-0000-0000-0000-000000000003");
        var baseTime = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

        var invHigh = new CustomerInvoice
        {
            Id = idHigh,
            TenantId = tenantId,
            InvoiceNumber = "INV-B",
            Status = InvoiceStatus.Paid,
            CustomerContactId = Guid.NewGuid(),
            PayerContactId = Guid.NewGuid(),
            CurrencyCode = "SAR",
            SubtotalAmount = 200m,
            TotalAmount = 200m,
            PaidAmount = 200m,
            IssuedAtUtc = baseTime.AddHours(1),
        };
        var invLow = new CustomerInvoice
        {
            Id = idLow,
            TenantId = tenantId,
            InvoiceNumber = "INV-A",
            Status = InvoiceStatus.Issued,
            CustomerContactId = Guid.NewGuid(),
            PayerContactId = Guid.NewGuid(),
            CurrencyCode = "SAR",
            SubtotalAmount = 200m,
            TotalAmount = 200m,
            PaidAmount = 0m,
            IssuedAtUtc = baseTime.AddHours(3),
        };
        var invThird = new CustomerInvoice
        {
            Id = idThird,
            TenantId = tenantId,
            InvoiceNumber = "INV-C",
            Status = InvoiceStatus.PartiallyPaid,
            CustomerContactId = Guid.NewGuid(),
            PayerContactId = Guid.NewGuid(),
            CurrencyCode = "SAR",
            SubtotalAmount = 500m,
            TotalAmount = 500m,
            PaidAmount = 100m,
            IssuedAtUtc = baseTime.AddHours(2),
        };
        db.CustomerInvoices.AddRange(invHigh, invLow, invThird);
        await db.SaveChangesAsync();
        invHigh.CreatedAt = baseTime.AddHours(1);
        invLow.CreatedAt = baseTime.AddHours(3);
        invThird.CreatedAt = baseTime.AddHours(2);
        await db.SaveChangesAsync();

        var repo = new CustomerInvoiceRepository(db);

        var (ascInvoices, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            null,
            "invoiceNumber",
            "ASC"
        );
        ascInvoices.Select(x => x.InvoiceNumber).Should().ContainInOrder("INV-A", "INV-B", "INV-C");

        var (descOutstanding, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            null,
            "outstandingAmount",
            "DESC"
        );
        descOutstanding
            .Select(x => x.InvoiceNumber)
            .Should()
            .ContainInOrder("INV-C", "INV-A", "INV-B");

        var (ascTotalTie, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            null,
            "totalAmount",
            "asc"
        );
        ascTotalTie.Select(x => x.Id).Should().ContainInOrder(idLow, idHigh, idThird);

        var (fallback, _) = await repo.GetPagedAsync(1, 20, null, null, null, "drop table", "asc");
        fallback.Select(x => x.InvoiceNumber).Should().ContainInOrder("INV-A", "INV-C", "INV-B");
    }

    [Fact]
    public async Task RecordedPaymentRepository_SupportsAscDescTieBreakAndInvalidFallback()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var options = new DbContextOptionsBuilder<SqlServerFinanceDbContext>()
            .UseInMemoryDatabase($"finance-pay-sort-{Guid.NewGuid():N}")
            .Options;

        await using var db = new SqlServerFinanceDbContext(
            options,
            new DatabaseOptions(),
            currentUser
        );

        var idLow = new Guid("00000000-0000-0000-0000-000000000010");
        var idHigh = new Guid("00000000-0000-0000-0000-000000000020");
        var idThird = new Guid("00000000-0000-0000-0000-000000000030");
        var baseTime = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

        var payHigh = new RecordedPayment
        {
            Id = idHigh,
            TenantId = tenantId,
            PaymentNumber = "PAY-2",
            Status = PaymentStatus.Recorded,
            Method = PaymentMethod.Cash,
            CurrencyCode = "SAR",
            Amount = 150m,
            AllocatedAmount = 50m,
            PayerContactId = Guid.NewGuid(),
            RecordedAtUtc = baseTime.AddHours(1),
            RecordedByActorId = Guid.NewGuid(),
            IdempotencyKey = "k1",
        };
        var payLow = new RecordedPayment
        {
            Id = idLow,
            TenantId = tenantId,
            PaymentNumber = "PAY-1",
            Status = PaymentStatus.Allocated,
            Method = PaymentMethod.Card,
            CurrencyCode = "SAR",
            Amount = 150m,
            AllocatedAmount = 150m,
            PayerContactId = Guid.NewGuid(),
            RecordedAtUtc = baseTime.AddHours(3),
            RecordedByActorId = Guid.NewGuid(),
            IdempotencyKey = "k2",
        };
        var payThird = new RecordedPayment
        {
            Id = idThird,
            TenantId = tenantId,
            PaymentNumber = "PAY-3",
            Status = PaymentStatus.Recorded,
            Method = PaymentMethod.BankTransfer,
            CurrencyCode = "SAR",
            Amount = 400m,
            AllocatedAmount = 0m,
            PayerContactId = Guid.NewGuid(),
            RecordedAtUtc = baseTime.AddHours(2),
            RecordedByActorId = Guid.NewGuid(),
            IdempotencyKey = "k3",
        };
        db.RecordedPayments.AddRange(payHigh, payLow, payThird);
        await db.SaveChangesAsync();
        payHigh.CreatedAt = baseTime.AddHours(1);
        payLow.CreatedAt = baseTime.AddHours(3);
        payThird.CreatedAt = baseTime.AddHours(2);
        await db.SaveChangesAsync();

        var repo = new RecordedPaymentRepository(db);

        var (ascNumber, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            null,
            "paymentNumber",
            "asc"
        );
        ascNumber.Select(x => x.PaymentNumber).Should().ContainInOrder("PAY-1", "PAY-2", "PAY-3");

        var (descAmount, _) = await repo.GetPagedAsync(1, 20, null, null, null, "amount", "desc");
        descAmount.Select(x => x.Id).Should().ContainInOrder(idThird, idLow, idHigh);

        var (fallback, _) = await repo.GetPagedAsync(1, 20, null, null, null, "unknownCol", "asc");
        fallback.Select(x => x.PaymentNumber).Should().ContainInOrder("PAY-1", "PAY-3", "PAY-2");
    }
}
