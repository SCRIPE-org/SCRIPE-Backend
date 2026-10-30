using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Commands;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;

namespace Finance.Infrastructure.CrossModule;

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

    public FinanceContract(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        IFinanceUnitOfWork unitOfWork)
    {
        _invoices = invoices;
        _lines = lines;
        _unitOfWork = unitOfWork;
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
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || enrollmentId == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.Required, "TenantId and EnrollmentId are required.");
        }

        // 1. Idempotency check: check if an invoice with this source reference already exists
        var (existingList, _) = await _invoices.GetPagedAsync(1, 50, null, null, null, ct);
        var existing = existingList.FirstOrDefault(i =>
            i.TenantId == tenantId &&
            string.Equals(i.SourceReference, idempotencyKey, StringComparison.OrdinalIgnoreCase));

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

        // 2. Generate canonical invoice number
        var invoiceNumber = await GenerateInvoiceNumberAsync(ct);
        var normalizedCurrency = string.IsNullOrWhiteSpace(currencyCode) ? "SAR" : currencyCode.Trim().ToUpperInvariant();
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
            SourceReference = idempotencyKey,
            IssuedAtUtc = DateTime.UtcNow,
            DueAtUtc = DateTime.UtcNow.AddDays(30)
        };

        var line = new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            InvoiceId = invoiceId,
            LineType = InvoiceLineType.Charge,
            Description = string.IsNullOrWhiteSpace(description) ? "Academy Program Enrollment Fee" : description.Trim(),
            Quantity = 1m,
            UnitAmount = amount,
            DiscountAmount = 0m,
            TaxAmount = 0m,
            TotalAmount = amount,
            SortOrder = 1
        };

        await _invoices.AddAsync(invoice, ct);
        await _lines.AddAsync(line, ct);
        await _unitOfWork.SaveChangesAsync(ct);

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
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(invoiceReference))
        {
            return Result.Success<FinanceInvoiceSummaryDto?>(null);
        }

        var (items, _) = await _invoices.GetPagedAsync(1, 50, null, null, null, ct);
        var match = items.FirstOrDefault(i =>
            i.TenantId == tenantId &&
            (string.Equals(i.InvoiceNumber, invoiceReference.Trim(), StringComparison.OrdinalIgnoreCase) ||
             string.Equals(i.SourceReference, invoiceReference.Trim(), StringComparison.OrdinalIgnoreCase)));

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
