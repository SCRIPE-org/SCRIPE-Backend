using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Finance.Application.Tests.Services;

public class FinanceContractIntegrityTests
{
    private readonly ICustomerInvoiceRepository _invoices =
        Substitute.For<ICustomerInvoiceRepository>();
    private readonly ICustomerInvoiceLineRepository _lines =
        Substitute.For<ICustomerInvoiceLineRepository>();
    private readonly IFinanceUnitOfWork _unitOfWork = Substitute.For<IFinanceUnitOfWork>();

    private readonly FinanceContract _sut;

    public FinanceContractIntegrityTests()
    {
        _sut = new FinanceContract(_invoices, _lines, _unitOfWork);
    }

    [Fact]
    public async Task CreateEnrollmentInvoice_FirstAttempt_CreatesInvoiceWithSequentialNumber()
    {
        var tenantId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var customerContactId = Guid.NewGuid();
        var payerContactId = Guid.NewGuid();
        var idempotencyKey = $"ACADEMY-ENROLL-{enrollmentId:N}";

        _invoices
            .GetBySourceReferenceAsync(tenantId, idempotencyKey, Arg.Any<CancellationToken>())
            .Returns((CustomerInvoice?)null);

        _invoices
            .InvoiceNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _sut.CreateEnrollmentInvoiceAsync(
            tenantId,
            enrollmentId,
            customerContactId,
            payerContactId,
            1200m,
            "SAR",
            "Junior Term 1",
            idempotencyKey
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.InvoiceNumber.Should().StartWith("INV-");
        result.Value.SourceReference.Should().Be(idempotencyKey);
        result.Value.TotalAmount.Should().Be(1200m);
        result.Value.Status.Should().Be("Issued");

        await _invoices
            .Received(1)
            .AddAsync(
                Arg.Is<CustomerInvoice>(i =>
                    i.TenantId == tenantId
                    && i.CustomerContactId == customerContactId
                    && i.PayerContactId == payerContactId
                    && i.SourceReference == idempotencyKey
                    && i.TotalAmount == 1200m
                ),
                Arg.Any<CancellationToken>()
            );

        await _lines
            .Received(1)
            .AddAsync(
                Arg.Is<CustomerInvoiceLine>(l => l.TenantId == tenantId && l.TotalAmount == 1200m),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateEnrollmentInvoice_IdempotentRetry_ReturnsExistingInvoiceWithoutDuplicates()
    {
        var tenantId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var customerContactId = Guid.NewGuid();
        var payerContactId = Guid.NewGuid();
        var idempotencyKey = $"ACADEMY-ENROLL-{enrollmentId:N}";
        var existingInvoiceId = Guid.NewGuid();

        var existingInvoice = new CustomerInvoice
        {
            Id = existingInvoiceId,
            TenantId = tenantId,
            InvoiceNumber = "INV-20261031-ABC123",
            Status = InvoiceStatus.Issued,
            TotalAmount = 1200m,
            CurrencyCode = "SAR",
            CustomerContactId = customerContactId,
            PayerContactId = payerContactId,
            SourceReference = idempotencyKey,
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
        };

        _invoices
            .GetBySourceReferenceAsync(tenantId, idempotencyKey, Arg.Any<CancellationToken>())
            .Returns(existingInvoice);

        var result = await _sut.CreateEnrollmentInvoiceAsync(
            tenantId,
            enrollmentId,
            customerContactId,
            payerContactId,
            1200m,
            "SAR",
            "Junior Term 1",
            idempotencyKey
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.InvoiceId.Should().Be(existingInvoiceId);
        result.Value.InvoiceNumber.Should().Be("INV-20261031-ABC123");

        await _invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());
        await _lines
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoiceLine>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetInvoiceByReference_WithSourceReference_ReturnsInvoice()
    {
        var tenantId = Guid.NewGuid();
        var reference = "ACADEMY-ENROLL-SAMPLE123";
        var invoice = new CustomerInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            InvoiceNumber = "INV-20261031-XYZ888",
            Status = InvoiceStatus.Issued,
            TotalAmount = 900m,
            CurrencyCode = "SAR",
            CustomerContactId = Guid.NewGuid(),
            PayerContactId = Guid.NewGuid(),
            SourceReference = reference,
        };

        _invoices
            .GetBySourceReferenceAsync(tenantId, reference, Arg.Any<CancellationToken>())
            .Returns(invoice);

        var result = await _sut.GetInvoiceByReferenceAsync(tenantId, reference);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.InvoiceNumber.Should().Be("INV-20261031-XYZ888");
        result.Value.SourceReference.Should().Be(reference);
    }

    [Fact]
    public async Task GetInvoiceByReference_FallbackToInvoiceNumber_UsesIndexedTenantQuery()
    {
        var tenantId = Guid.NewGuid();
        var invNumber = "INV-20261108-UNINDEXED";
        var invoice = new CustomerInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            InvoiceNumber = invNumber,
            Status = InvoiceStatus.Issued,
            TotalAmount = 1500m,
            CurrencyCode = "SAR",
            CustomerContactId = Guid.NewGuid(),
            PayerContactId = Guid.NewGuid(),
        };

        _invoices
            .GetBySourceReferenceAsync(tenantId, invNumber, Arg.Any<CancellationToken>())
            .Returns((CustomerInvoice?)null);

        _invoices
            .GetByInvoiceNumberAsync(tenantId, invNumber, Arg.Any<CancellationToken>())
            .Returns(invoice);

        var result = await _sut.GetInvoiceByReferenceAsync(tenantId, invNumber);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.InvoiceNumber.Should().Be(invNumber);

        // Verify direct indexed repository lookup was called, not fragile pagination
        await _invoices
            .Received(1)
            .GetByInvoiceNumberAsync(tenantId, invNumber, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetReceivableDetailsByReference_VoidedInvoice_TreatsBalanceAsZeroAndNotOverdue()
    {
        var tenantId = Guid.NewGuid();
        var invNumber = "INV-20261108-VOIDED";
        var voidedInvoice = new CustomerInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            InvoiceNumber = invNumber,
            Status = InvoiceStatus.Voided,
            TotalAmount = 2500m,
            PaidAmount = 0m,
            AdjustmentAmount = 0m,
            CurrencyCode = "SAR",
            DueAtUtc = DateTime.UtcNow.AddDays(-10), // in the past, but invoice is voided!
        };

        _invoices
            .GetBySourceReferenceAsync(tenantId, invNumber, Arg.Any<CancellationToken>())
            .Returns(voidedInvoice);

        var result = await _sut.GetReceivableDetailsByReferenceAsync(tenantId, invNumber);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.OutstandingAmount.Should().Be(0m);
        result.Value.TotalAmount.Should().Be(0m);
        result.Value.IsOverdue.Should().BeFalse();
        result.Value.DaysOverdue.Should().Be(0);
        result.Value.Status.Should().Be("Voided");
    }

    [Fact]
    public async Task GetReceivableDetailsByReference_PartialPaymentAndAdjustments_CalculatesCanonicalBalance()
    {
        var tenantId = Guid.NewGuid();
        var invNumber = "INV-20261108-PARTIAL";
        var invoice = new CustomerInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            InvoiceNumber = invNumber,
            Status = InvoiceStatus.PartiallyPaid,
            TotalAmount = 1000m,
            AdjustmentAmount = -100m, // -100 discount/adjustment -> EffectiveTotal = 900
            PaidAmount = 400m, // 400 paid -> Outstanding = 500
            CurrencyCode = "SAR",
            DueAtUtc = DateTime.UtcNow.AddDays(15),
        };

        _invoices
            .GetBySourceReferenceAsync(tenantId, invNumber, Arg.Any<CancellationToken>())
            .Returns(invoice);

        var result = await _sut.GetReceivableDetailsByReferenceAsync(tenantId, invNumber);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.TotalAmount.Should().Be(1000m);
        result.Value.AdjustmentAmount.Should().Be(-100m);
        result.Value.PaidAmount.Should().Be(400m);
        result.Value.OutstandingAmount.Should().Be(500m);
        result.Value.IsOverdue.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("SA")]
    [InlineData("123")]
    public async Task CreateEnrollmentInvoice_WhenCurrencyMissingOrInvalid_FailsValidationWithoutFabricatingSar(
        string invalidCurrency
    )
    {
        var result = await _sut.CreateEnrollmentInvoiceAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            500m,
            invalidCurrency,
            "Junior Term 1",
            "ACADEMY-ENROLL-INVALID-CURR"
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());
    }
}
