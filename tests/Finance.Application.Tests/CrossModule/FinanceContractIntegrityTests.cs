using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Application.Abstractions;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Infrastructure.CrossModule;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using AwesomeAssertions;

namespace Finance.Application.Tests.CrossModule;

public class FinanceContractIntegrityTests
{
    private readonly ICustomerInvoiceRepository _invoices = Substitute.For<ICustomerInvoiceRepository>();
    private readonly ICustomerInvoiceLineRepository _lines = Substitute.For<ICustomerInvoiceLineRepository>();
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
        var customerPartyId = Guid.NewGuid();
        var payerPartyId = Guid.NewGuid();
        var idempotencyKey = $"ACADEMY-ENROLL-{enrollmentId:N}";

        _invoices.GetBySourceReferenceAsync(tenantId, idempotencyKey, Arg.Any<CancellationToken>())
            .Returns((CustomerInvoice?)null);

        _invoices.InvoiceNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _sut.CreateEnrollmentInvoiceAsync(
            tenantId, enrollmentId, customerPartyId, payerPartyId, 1200m, "SAR", "Junior Term 1", idempotencyKey);

        result.IsSuccess.Should().BeTrue();
        result.Value.InvoiceNumber.Should().StartWith("INV-");
        result.Value.SourceReference.Should().Be(idempotencyKey);
        result.Value.TotalAmount.Should().Be(1200m);
        result.Value.Status.Should().Be("Issued");

        await _invoices.Received(1).AddAsync(Arg.Is<CustomerInvoice>(i =>
            i.TenantId == tenantId &&
            i.CustomerPartyId == customerPartyId &&
            i.PayerPartyId == payerPartyId &&
            i.SourceReference == idempotencyKey &&
            i.TotalAmount == 1200m
        ), Arg.Any<CancellationToken>());

        await _lines.Received(1).AddAsync(Arg.Is<CustomerInvoiceLine>(l =>
            l.TenantId == tenantId &&
            l.TotalAmount == 1200m
        ), Arg.Any<CancellationToken>());

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateEnrollmentInvoice_IdempotentRetry_ReturnsExistingInvoiceWithoutDuplicates()
    {
        var tenantId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var customerPartyId = Guid.NewGuid();
        var payerPartyId = Guid.NewGuid();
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
            CustomerPartyId = customerPartyId,
            PayerPartyId = payerPartyId,
            SourceReference = idempotencyKey,
            CreatedAt = DateTime.UtcNow.AddMinutes(-5)
        };

        // Source reference lookup returns the pre-existing invoice
        _invoices.GetBySourceReferenceAsync(tenantId, idempotencyKey, Arg.Any<CancellationToken>())
            .Returns(existingInvoice);

        var result = await _sut.CreateEnrollmentInvoiceAsync(
            tenantId, enrollmentId, customerPartyId, payerPartyId, 1200m, "SAR", "Junior Term 1", idempotencyKey);

        result.IsSuccess.Should().BeTrue();
        result.Value.InvoiceId.Should().Be(existingInvoiceId);
        result.Value.InvoiceNumber.Should().Be("INV-20261031-ABC123");

        // Verify no duplicate entities were staged or saved
        await _invoices.DidNotReceive().AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());
        await _lines.DidNotReceive().AddAsync(Arg.Any<CustomerInvoiceLine>(), Arg.Any<CancellationToken>());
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
            CustomerPartyId = Guid.NewGuid(),
            PayerPartyId = Guid.NewGuid(),
            SourceReference = reference
        };

        _invoices.GetBySourceReferenceAsync(tenantId, reference, Arg.Any<CancellationToken>())
            .Returns(invoice);

        var result = await _sut.GetInvoiceByReferenceAsync(tenantId, reference);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.InvoiceNumber.Should().Be("INV-20261031-XYZ888");
        result.Value.SourceReference.Should().Be(reference);
    }
}
