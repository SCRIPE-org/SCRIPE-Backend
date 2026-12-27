using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Domain.Entities;

namespace Finance.Infrastructure.Services;

public sealed partial class FinanceContract
{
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

        var featureCheck = await EnsureFinanceEnabledAsync(tenantId, ct);
        if (!featureCheck.IsSuccess)
        {
            return featureCheck.Error;
        }

        var match = await ResolveInvoiceByReferenceAsync(tenantId, invoiceReference.Trim(), ct);
        return match is null
            ? Result.Success<FinanceInvoiceSummaryDto?>(null)
            : Result.Success<FinanceInvoiceSummaryDto?>(ToSummaryDto(match));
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

        var featureCheck = await EnsureFinanceEnabledAsync(tenantId, ct);
        if (!featureCheck.IsSuccess)
        {
            return featureCheck.Error;
        }

        var match = await ResolveInvoiceByReferenceAsync(tenantId, invoiceReference.Trim(), ct);
        if (match == null || match.TenantId != tenantId)
        {
            return Result.Success<FinanceReceivableDetailsDto?>(null);
        }

        var now = DateTime.UtcNow;
        var isVoided = match.Status == InvoiceStatus.Voided;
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

        var allocationDtos = await LoadAllocationSummariesAsync(tenantId, match, isVoided, ct);

        return Result.Success<FinanceReceivableDetailsDto?>(
            new FinanceReceivableDetailsDto(
                match.Id,
                match.InvoiceNumber,
                match.Status.ToString(),
                totalAmount,
                adjustmentAmount,
                paidAmount,
                outstandingAmount,
                match.CurrencyCode,
                match.CustomerContactId,
                match.PayerContactId,
                match.Source,
                match.SourceReference,
                match.IssuedAtUtc,
                match.DueAtUtc,
                isOverdue,
                daysOverdue,
                now,
                allocationDtos
            )
        );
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

        var featureCheck = await EnsureFinanceEnabledAsync(tenantId, ct);
        if (!featureCheck.IsSuccess)
        {
            return featureCheck.Error;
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

    private async Task<CustomerInvoice?> ResolveInvoiceByReferenceAsync(
        Guid tenantId,
        string trimmed,
        CancellationToken ct
    )
    {
        var match = await _invoices.GetBySourceReferenceAsync(tenantId, trimmed, ct);
        if (match == null)
        {
            match = await _invoices.GetByInvoiceNumberAsync(tenantId, trimmed, ct);
        }

        if (match == null && Guid.TryParse(trimmed, out var parsedInvoiceId))
        {
            var byId = await _invoices.GetByIdAsync(parsedInvoiceId, ct);
            if (byId != null && byId.TenantId == tenantId)
            {
                match = byId;
            }
        }

        return match;
    }

    private async Task<List<FinancePaymentAllocationSummaryDto>> LoadAllocationSummariesAsync(
        Guid tenantId,
        CustomerInvoice match,
        bool isVoided,
        CancellationToken ct
    )
    {
        var allocationDtos = new List<FinancePaymentAllocationSummaryDto>();
        if (_allocations == null || isVoided)
            return allocationDtos;

        var allocations = await _allocations.GetByInvoiceIdAsync(match.Id, ct);
        foreach (var alloc in allocations.Where(a => a.TenantId == tenantId))
        {
            var paymentNumber = "REC-PAY";
            var currency = match.CurrencyCode;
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
                        var receipts = await _receipts.GetByRecordedPaymentIdAsync(payment.Id, ct);
                        var primaryReceipt = receipts.FirstOrDefault(r => r.TenantId == tenantId);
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

        return allocationDtos;
    }
}
