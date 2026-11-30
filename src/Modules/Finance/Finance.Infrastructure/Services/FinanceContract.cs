using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Commands;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Services;

/// <summary>
/// Canonical implementation of IFinanceContract in Finance.Infrastructure.
/// Ensures accounting truth: only Finance may create invoices, generate invoice numbers,
/// and record customer receivables.
/// </summary>
public sealed class FinanceContract : IFinanceContract
{
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly ICustomerInvoiceLineRepository _lines;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly IPaymentAllocationRepository? _allocations;
    private readonly IRecordedPaymentRepository? _payments;
    private readonly IPaymentReceiptRepository? _receipts;

    public FinanceContract(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        IFinanceUnitOfWork unitOfWork,
        IPaymentAllocationRepository? allocations = null,
        IRecordedPaymentRepository? payments = null,
        IPaymentReceiptRepository? receipts = null
    )
    {
        _invoices = invoices;
        _lines = lines;
        _unitOfWork = unitOfWork;
        _allocations = allocations;
        _payments = payments;
        _receipts = receipts;
    }

    public async Task<Result<FinanceInvoiceSummaryDto>> CreateEnrollmentInvoiceAsync(
        Guid tenantId,
        Guid enrollmentId,
        Guid customerPartyId,
        Guid payerPartyId,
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

        var normalizedKey = idempotencyKey?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedKey))
        {
            return Error.Validation(
                ErrorCodes.Required,
                "An idempotencyKey / source reference is required."
            );
        }

        // 1. Direct database lookup by source reference (durable idempotency)
        var existing = await _invoices.GetBySourceReferenceAsync(tenantId, normalizedKey, ct);
        if (existing != null)
        {
            return new FinanceInvoiceSummaryDto(
                existing.Id,
                existing.InvoiceNumber,
                existing.Status.ToString(),
                existing.TotalAmount,
                existing.CurrencyCode,
                existing.CustomerPartyId,
                existing.PayerPartyId,
                existing.SourceReference,
                existing.CreatedAt
            );
        }

        // 2. Generate canonical sequential invoice number following Finance INV-{date}-{suffix} pattern
        var invoiceNumber = await GenerateInvoiceNumberAsync(ct);
        var normalizedCurrency = string.IsNullOrWhiteSpace(currencyCode)
            ? "SAR"
            : currencyCode.Trim().ToUpperInvariant();
        var invoiceId = Guid.NewGuid();

        var invoice = new CustomerInvoice
        {
            Id = invoiceId,
            TenantId = tenantId,
            InvoiceNumber = invoiceNumber,
            Status = InvoiceStatus.Issued,
            CustomerPartyId = customerPartyId,
            PayerPartyId = payerPartyId,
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
                return new FinanceInvoiceSummaryDto(
                    collision.Id,
                    collision.InvoiceNumber,
                    collision.Status.ToString(),
                    collision.TotalAmount,
                    collision.CurrencyCode,
                    collision.CustomerPartyId,
                    collision.PayerPartyId,
                    collision.SourceReference,
                    collision.CreatedAt
                );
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

        return new FinanceInvoiceSummaryDto(
            invoice.Id,
            invoice.InvoiceNumber,
            invoice.Status.ToString(),
            invoice.TotalAmount,
            invoice.CurrencyCode,
            invoice.CustomerPartyId,
            invoice.PayerPartyId,
            invoice.SourceReference,
            invoice.CreatedAt
        );
    }

    public async Task<Result<FinanceInvoiceSummaryDto?>> GetInvoiceByReferenceAsync(
        Guid tenantId,
        string invoiceReference,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(invoiceReference))
        {
            return Result.Success<FinanceInvoiceSummaryDto?>(null);
        }

        var trimmed = invoiceReference.Trim();

        // 1. Direct lookup by source reference (tenant-scoped)
        var match = await _invoices.GetBySourceReferenceAsync(tenantId, trimmed, ct);

        // 2. Direct lookup by invoice number (tenant-scoped, replaces fragile pagination)
        if (match == null)
        {
            match = await _invoices.GetByInvoiceNumberAsync(tenantId, trimmed, ct);
        }

        // 3. Direct lookup by invoice Guid if reference is a GUID
        if (match == null && Guid.TryParse(trimmed, out var parsedInvoiceId))
        {
            var byId = await _invoices.GetByIdAsync(parsedInvoiceId, ct);
            if (byId != null && byId.TenantId == tenantId)
            {
                match = byId;
            }
        }

        if (match == null)
        {
            return Result.Success<FinanceInvoiceSummaryDto?>(null);
        }

        var dto = new FinanceInvoiceSummaryDto(
            match.Id,
            match.InvoiceNumber,
            match.Status.ToString(),
            match.TotalAmount,
            match.CurrencyCode,
            match.CustomerPartyId,
            match.PayerPartyId,
            match.SourceReference,
            match.CreatedAt
        );

        return Result.Success<FinanceInvoiceSummaryDto?>(dto);
    }

    public async Task<Result<FinanceReceivableDetailsDto?>> GetReceivableDetailsByReferenceAsync(
        Guid tenantId,
        string invoiceReference,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(invoiceReference))
        {
            return Result.Success<FinanceReceivableDetailsDto?>(null);
        }

        var trimmed = invoiceReference.Trim();

        // 1. Direct lookup by source reference (tenant-scoped)
        var match = await _invoices.GetBySourceReferenceAsync(tenantId, trimmed, ct);

        // 2. Direct lookup by invoice number (tenant-scoped, replaces fragile pagination)
        if (match == null)
        {
            match = await _invoices.GetByInvoiceNumberAsync(tenantId, trimmed, ct);
        }

        // 3. Fallback lookup by Guid
        if (match == null && Guid.TryParse(trimmed, out var parsedInvoiceId))
        {
            var byId = await _invoices.GetByIdAsync(parsedInvoiceId, ct);
            if (byId != null && byId.TenantId == tenantId)
            {
                match = byId;
            }
        }

        if (match == null || match.TenantId != tenantId)
        {
            return Result.Success<FinanceReceivableDetailsDto?>(null);
        }

        var now = DateTime.UtcNow;
        var isVoided = match.Status == InvoiceStatus.Voided;

        // Canonical Finance calculations incorporating adjustments, partial payments, and void state
        var totalAmount = isVoided ? 0m : match.TotalAmount;
        var adjustmentAmount = isVoided ? 0m : match.AdjustmentAmount;
        var paidAmount = isVoided ? 0m : match.PaidAmount;
        var outstandingAmount = isVoided ? 0m : match.OutstandingAmount;

        var isOverdue =
            !isVoided
            && outstandingAmount > 0
            && match.DueAtUtc.HasValue
            && match.DueAtUtc.Value < now;
        var daysOverdue = isOverdue ? (int)Math.Max(0, (now - match.DueAtUtc!.Value).TotalDays) : 0;

        var allocationDtos = new List<FinancePaymentAllocationSummaryDto>();
        if (_allocations != null && !isVoided)
        {
            var allocations = await _allocations.GetByInvoiceIdAsync(match.Id, ct);
            foreach (var alloc in allocations.Where(a => a.TenantId == tenantId))
            {
                string paymentNumber = "REC-PAY";
                string currency = match.CurrencyCode;
                string? receiptNumber = null;

                if (_payments != null)
                {
                    var payment = await _payments.GetByIdAsync(alloc.PaymentId, ct);
                    if (payment != null && payment.TenantId == tenantId)
                    {
                        paymentNumber = payment.PaymentNumber;
                        currency = payment.CurrencyCode;

                        if (_receipts != null)
                        {
                            var receipts = await _receipts.GetByRecordedPaymentIdAsync(
                                payment.Id,
                                ct
                            );
                            var primaryReceipt = receipts.FirstOrDefault(r =>
                                r.TenantId == tenantId
                            );
                            if (primaryReceipt != null)
                            {
                                receiptNumber = primaryReceipt.ReceiptNumber;
                            }
                        }
                    }
                }

                allocationDtos.Add(
                    new FinancePaymentAllocationSummaryDto(
                        alloc.PaymentId,
                        paymentNumber,
                        alloc.Amount,
                        currency,
                        alloc.AllocatedAtUtc,
                        receiptNumber
                    )
                );
            }
        }

        var details = new FinanceReceivableDetailsDto(
            match.Id,
            match.InvoiceNumber,
            match.Status.ToString(),
            totalAmount,
            adjustmentAmount,
            paidAmount,
            outstandingAmount,
            match.CurrencyCode,
            match.CustomerPartyId,
            match.PayerPartyId,
            match.Source,
            match.SourceReference,
            match.IssuedAtUtc,
            match.DueAtUtc,
            isOverdue,
            daysOverdue,
            now,
            allocationDtos
        );

        return Result.Success<FinanceReceivableDetailsDto?>(details);
    }

    public async Task<
        Result<IReadOnlyList<FinanceReceivableDetailsDto>>
    > GetReceivablesBySourceReferencesAsync(
        Guid tenantId,
        IEnumerable<string> sourceReferences,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || sourceReferences == null)
        {
            return Result.Success<IReadOnlyList<FinanceReceivableDetailsDto>>(
                Array.Empty<FinanceReceivableDetailsDto>()
            );
        }

        var distinctRefs = sourceReferences
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct()
            .ToList();
        if (distinctRefs.Count == 0)
        {
            return Result.Success<IReadOnlyList<FinanceReceivableDetailsDto>>(
                Array.Empty<FinanceReceivableDetailsDto>()
            );
        }

        var results = new List<FinanceReceivableDetailsDto>();
        foreach (var reference in distinctRefs)
        {
            var detailsResult = await GetReceivableDetailsByReferenceAsync(tenantId, reference, ct);
            if (detailsResult.IsSuccess && detailsResult.Value != null)
            {
                results.Add(detailsResult.Value);
            }
        }

        return Result.Success<IReadOnlyList<FinanceReceivableDetailsDto>>(results);
    }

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
