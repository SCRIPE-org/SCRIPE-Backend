using AstraFlow.Assertions;
using Core.Infrastructure.Database;
using Finance.Application.Abstractions;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Finance.Application.Tests.Persistence;

/// <summary>Verifies Finance discards failed tracked writes before a scoped context is reused.</summary>
public sealed class FinanceUnitOfWorkTests
{
    [Theory]
    [InlineData(
        PostgresErrorCodes.UniqueViolation,
        "IX_recorded_payments_tenant_id_idempotency_key",
        true
    )]
    [InlineData(
        PostgresErrorCodes.UniqueViolation,
        "IX_recorded_payments_tenant_id_payment_number",
        false
    )]
    [InlineData(
        PostgresErrorCodes.ForeignKeyViolation,
        "IX_recorded_payments_tenant_id_idempotency_key",
        false
    )]
    public void IsUniqueConstraintViolation_RequiresExpectedPostgreSqlConstraint(
        string sqlState,
        string? constraintName,
        bool expected
    )
    {
        var options = new DbContextOptionsBuilder<TestFinanceDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused")
            .Options;
        using var context = new TestFinanceDbContext(options);
        var unitOfWork = new FinanceUnitOfWork(context);
        var providerException = new PostgresException(
            "Synthetic provider failure.",
            "ERROR",
            "ERROR",
            sqlState,
            constraintName: constraintName
        );
        var updateException = new DbUpdateException(
            "Provider rejected the update.",
            providerException
        );

        unitOfWork
            .IsUniqueConstraintViolation(
                updateException,
                FinanceUniqueConstraint.RecordedPaymentIdempotencyKey
            )
            .Should()
            .Be(expected);
    }

    [Fact]
    public void DiscardTrackedChangesAfterFailedSave_ClearsTrackedFinancialEntities()
    {
        var options = new DbContextOptionsBuilder<TestFinanceDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused")
            .Options;
        using var context = new TestFinanceDbContext(options);
        context.PaymentAllocations.Add(
            new PaymentAllocation
            {
                Id = Guid.NewGuid(),
                PaymentId = Guid.NewGuid(),
                InvoiceId = Guid.NewGuid(),
                Amount = 10m,
                AllocatedAtUtc = DateTime.UtcNow,
                IdempotencyKey = "failed-allocation",
            }
        );

        var unitOfWork = new FinanceUnitOfWork(context);
        context.ChangeTracker.Entries().Should().NotBeEmpty();

        unitOfWork.DiscardTrackedChangesAfterFailedSave();

        context.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact]
    public void IsConcurrencyConflict_And_IsUniqueConstraintViolation_HandleNonEfExceptionsSafely()
    {
        var options = new DbContextOptionsBuilder<TestFinanceDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused")
            .Options;
        using var context = new TestFinanceDbContext(options);
        var unitOfWork = new FinanceUnitOfWork(context);

        unitOfWork
            .IsConcurrencyConflict(new DbUpdateConcurrencyException("stale"))
            .Should()
            .BeTrue();
        unitOfWork.IsConcurrencyConflict(new DbUpdateException("other")).Should().BeFalse();
        unitOfWork.IsConcurrencyConflict(new InvalidOperationException("other")).Should().BeFalse();
        unitOfWork
            .IsUniqueConstraintViolation(
                new InvalidOperationException("non-ef"),
                FinanceUniqueConstraint.RecordedPaymentIdempotencyKey
            )
            .Should()
            .BeFalse();
    }

    private sealed class TestFinanceDbContext(DbContextOptions options)
        : FinanceDbContext(options, new DatabaseOptions());
}
