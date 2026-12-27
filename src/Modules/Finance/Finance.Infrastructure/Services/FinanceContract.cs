using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Finance.Application.Abstractions;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Services;

/// <summary>
/// Canonical implementation of <see cref="IFinanceContract"/> in Finance.Infrastructure.
/// Enforces accounting truth and <c>Finance.Enabled</c> capability gating.
/// </summary>
public sealed partial class FinanceContract : IFinanceContract
{
    private const string FinanceFeatureKey = "Finance.Enabled";

    private readonly ICustomerInvoiceRepository _invoices;
    private readonly ICustomerInvoiceLineRepository _lines;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly IPaymentAllocationRepository? _allocations;
    private readonly IRecordedPaymentRepository? _payments;
    private readonly IPaymentReceiptRepository? _receipts;
    private readonly IFeatureChecker? _featureChecker;

    public FinanceContract(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        IFinanceUnitOfWork unitOfWork,
        IPaymentAllocationRepository? allocations = null,
        IRecordedPaymentRepository? payments = null,
        IPaymentReceiptRepository? receipts = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _invoices = invoices;
        _lines = lines;
        _unitOfWork = unitOfWork;
        _allocations = allocations;
        _payments = payments;
        _receipts = receipts;
        _featureChecker = featureChecker;
    }

    public async Task<Result<FinanceInvoiceSummaryDto>> CreateEnrollmentInvoiceAsync(
        Guid tenantId,
        Guid enrollmentId,
        Guid customerContactId,
        Guid payerContactId,
        decimal amount,
        string currencyCode,
        string description,
        string idempotencyKey,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || enrollmentId == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.Required, "TenantId and EnrollmentId are required.");
        }

        var featureCheck = await EnsureFinanceEnabledAsync(tenantId, ct);
        if (!featureCheck.IsSuccess)
        {
            return featureCheck.Error;
        }

        var normalizedKey = idempotencyKey?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedKey))
        {
            return Error.Validation(
                ErrorCodes.Required,
                "An idempotencyKey / source reference is required."
            );
        }

        var existing = await _invoices.GetBySourceReferenceAsync(tenantId, normalizedKey, ct);
        if (existing != null)
        {
            return ToSummaryDto(existing);
        }

        var normalizedCurrency = currencyCode?.Trim().ToUpperInvariant();
        if (
            string.IsNullOrWhiteSpace(normalizedCurrency)
            || normalizedCurrency.Length != 3
            || !normalizedCurrency.All(char.IsLetter)
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                "A valid three-letter ISO 4217 currency code is required to issue an invoice."
            );
        }

        var invoiceNumber = await GenerateInvoiceNumberAsync(ct);
        var invoiceId = Guid.NewGuid();
        const string sourceEntityKey = "academy.enrollment";

        var invoice = new CustomerInvoice
        {
            Id = invoiceId,
            TenantId = tenantId,
            InvoiceNumber = invoiceNumber,
            Status = InvoiceStatus.Issued,
            CustomerContactId = customerContactId,
            PayerContactId = payerContactId,
            ScopeLevel = OperationalScopeLevel.Tenant,
            SourceEntityTypeKey = sourceEntityKey,
            SourceEntityId = enrollmentId,
            CurrencyCode = normalizedCurrency,
            SubtotalAmount = amount,
            DiscountAmount = 0m,
            TaxAmount = 0m,
            AdjustmentAmount = 0m,
            TotalAmount = amount,
            Source = "AcademyEnrollment",
            SourceReference = normalizedKey,
            IssuedAtUtc = DateTime.UtcNow,
            DueAtUtc = DateTime.UtcNow.AddDays(30),
        };

        var line = new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            InvoiceId = invoiceId,
            LineType = InvoiceLineType.Charge,
            Description = string.IsNullOrWhiteSpace(description)
                ? "Academy Program Enrollment Fee"
                : description.Trim(),
            Quantity = 1m,
            UnitAmount = amount,
            DiscountAmount = 0m,
            TaxAmount = 0m,
            TotalAmount = amount,
            SortOrder = 1,
            ScopeLevel = OperationalScopeLevel.Tenant,
            SourceEntityTypeKey = sourceEntityKey,
            SourceEntityId = enrollmentId,
        };

        await _invoices.AddAsync(invoice, ct);
        await _lines.AddAsync(line, ct);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            var collision = await _invoices.GetBySourceReferenceAsync(tenantId, normalizedKey, ct);
            if (collision != null)
            {
                return ToSummaryDto(collision);
            }

            if (
                _unitOfWork.IsUniqueConstraintViolation(
                    ex,
                    FinanceUniqueConstraint.CustomerInvoiceSourceReference
                )
                || _unitOfWork.IsUniqueConstraintViolation(
                    ex,
                    FinanceUniqueConstraint.CustomerInvoiceNumber
                )
            )
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    "Invoice with this source reference or number already exists."
                );
            }

            throw;
        }

        return ToSummaryDto(invoice);
    }

    private async Task<Result> EnsureFinanceEnabledAsync(Guid tenantId, CancellationToken ct)
    {
        if (
            _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(tenantId, FinanceFeatureKey, ct)
        )
        {
            return Error.Forbidden(
                ErrorCodes.FeatureDisabled,
                "Finance feature is disabled for this tenant."
            );
        }

        return Result.Success();
    }

    private static FinanceInvoiceSummaryDto ToSummaryDto(CustomerInvoice invoice) =>
        new(
            invoice.Id,
            invoice.InvoiceNumber,
            invoice.Status.ToString(),
            invoice.TotalAmount,
            invoice.CurrencyCode,
            invoice.CustomerContactId,
            invoice.PayerContactId,
            invoice.SourceReference,
            invoice.CreatedAt
        );

    private async Task<string> GenerateInvoiceNumberAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = $"INV-{DateTime.UtcNow:yyyyMMdd}-{RandomSuffix(6)}";
            if (!await _invoices.InvoiceNumberExistsAsync(candidate, ct))
                return candidate;
        }

        return $"INV-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..26];
    }

    private static string RandomSuffix(int length)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> buffer = stackalloc char[length];
        for (var index = 0; index < length; index++)
            buffer[index] = alphabet[Random.Shared.Next(alphabet.Length)];

        return new string(buffer);
    }
}
