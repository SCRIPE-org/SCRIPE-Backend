using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Domain.Enums;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Entities;

namespace Finance.Application.Queries;

internal static class FinanceQueryMapper
{
    public static CustomerInvoiceListResponse ToInvoiceList(
        CustomerInvoice invoice,
        IIdEncryptionService ids,
        string? payerDisplayName = null,
        bool headerAccessible = true
    ) =>
        new(
            ids.Encrypt(invoice.Id),
            invoice.InvoiceNumber,
            invoice.Status,
            ids.Encrypt(invoice.PayerContactId),
            headerAccessible
                ? FinanceResponseMapper.EncryptOptional(invoice.ReservationId, ids)
                : null,
            headerAccessible
                ? FinanceResponseMapper.EncryptOptional(invoice.SchedulableResourceId, ids)
                : null,
            invoice.CurrencyCode,
            invoice.TotalAmount,
            invoice.AdjustmentAmount,
            invoice.EffectiveTotalAmount,
            invoice.PaidAmount,
            invoice.OutstandingAmount,
            invoice.CreditAmount,
            invoice.IssuedAtUtc,
            invoice.DueAtUtc,
            payerDisplayName,
            invoice.ScopeLevel,
            headerAccessible ? FinanceResponseMapper.EncryptOptional(invoice.BranchId, ids) : null,
            headerAccessible ? FinanceResponseMapper.EncryptOptional(invoice.SiteId, ids) : null,
            headerAccessible
                ? FinanceResponseMapper.EncryptOptional(invoice.DepartmentId, ids)
                : null,
            headerAccessible ? invoice.SourceEntityTypeKey : null,
            headerAccessible
                ? FinanceResponseMapper.EncryptOptional(invoice.SourceEntityId, ids)
                : null
        );

    public static CustomerInvoiceResponse ToInvoice(
        CustomerInvoice invoice,
        IReadOnlyList<CustomerInvoiceLine> visibleLines,
        IReadOnlyList<CustomerInvoiceLine> redactedLines,
        bool headerAccessible,
        IIdEncryptionService ids,
        ILocalizer localizer,
        string? payerDisplayName = null
    )
    {
        var encryptedInvoiceId = ids.Encrypt(invoice.Id);
        var mappedLines = visibleLines
            .Select(line => new CustomerInvoiceLineResponse(
                ids.Encrypt(line.Id),
                encryptedInvoiceId,
                line.Description,
                line.LineType,
                line.Quantity,
                line.UnitAmount,
                line.DiscountAmount,
                line.TaxAmount,
                line.TotalAmount,
                line.SortOrder,
                FinanceResponseMapper.EncryptOptional(line.PriceSnapshotLineId, ids),
                line.ScopeLevel,
                FinanceResponseMapper.EncryptOptional(line.BranchId, ids),
                FinanceResponseMapper.EncryptOptional(line.SiteId, ids),
                FinanceResponseMapper.EncryptOptional(line.DepartmentId, ids),
                FinanceResponseMapper.EncryptOptional(line.FacilityResourceProfileId, ids),
                line.SourceEntityTypeKey,
                FinanceResponseMapper.EncryptOptional(line.SourceEntityId, ids),
                line.AllocatedAmount,
                line.RefundedAmount,
                line.OutstandingAmount,
                IsRedacted: false
            ))
            .ToList();

        var hasRedacted = redactedLines.Count > 0;
        var redactedAmount = hasRedacted ? redactedLines.Sum(l => l.TotalAmount) : 0m;
        if (hasRedacted)
        {
            var nextSort = mappedLines.Count > 0 ? mappedLines.Max(l => l.SortOrder) + 1 : 1;
            mappedLines.Add(
                new CustomerInvoiceLineResponse(
                    Id: "redacted",
                    InvoiceId: encryptedInvoiceId,
                    Description: localizer["finance.otherBranchesRestricted"],
                    LineType: InvoiceLineType.Charge,
                    Quantity: 1m,
                    UnitAmount: redactedAmount,
                    DiscountAmount: redactedLines.Sum(l => l.DiscountAmount),
                    TaxAmount: redactedLines.Sum(l => l.TaxAmount),
                    TotalAmount: redactedAmount,
                    SortOrder: nextSort,
                    PriceSnapshotLineId: null,
                    ScopeLevel: OperationalScopeLevel.Consolidated,
                    BranchId: null,
                    SiteId: null,
                    DepartmentId: null,
                    FacilityResourceProfileId: null,
                    SourceEntityTypeKey: null,
                    SourceEntityId: null,
                    AllocatedAmount: redactedLines.Sum(l => l.AllocatedAmount),
                    RefundedAmount: redactedLines.Sum(l => l.RefundedAmount),
                    OutstandingAmount: redactedLines.Sum(l => l.OutstandingAmount),
                    IsRedacted: true
                )
            );
        }

        return new CustomerInvoiceResponse(
            encryptedInvoiceId,
            invoice.InvoiceNumber,
            invoice.Status,
            ids.Encrypt(invoice.CustomerContactId),
            ids.Encrypt(invoice.PayerContactId),
            headerAccessible
                ? FinanceResponseMapper.EncryptOptional(invoice.ReservationId, ids)
                : null,
            headerAccessible
                ? FinanceResponseMapper.EncryptOptional(invoice.PriceSnapshotId, ids)
                : null,
            headerAccessible
                ? FinanceResponseMapper.EncryptOptional(invoice.SchedulableResourceId, ids)
                : null,
            headerAccessible
                ? FinanceResponseMapper.EncryptOptional(invoice.FacilityResourceProfileId, ids)
                : null,
            invoice.CurrencyCode,
            invoice.SubtotalAmount,
            invoice.DiscountAmount,
            invoice.TaxAmount,
            invoice.TotalAmount,
            invoice.AdjustmentAmount,
            invoice.EffectiveTotalAmount,
            invoice.PaidAmount,
            invoice.OutstandingAmount,
            invoice.CreditAmount,
            invoice.IssuedAtUtc,
            invoice.DueAtUtc,
            headerAccessible ? invoice.Source : null,
            headerAccessible ? invoice.SourceReference : null,
            mappedLines,
            payerDisplayName,
            invoice.ScopeLevel,
            headerAccessible ? FinanceResponseMapper.EncryptOptional(invoice.BranchId, ids) : null,
            headerAccessible ? FinanceResponseMapper.EncryptOptional(invoice.SiteId, ids) : null,
            headerAccessible
                ? FinanceResponseMapper.EncryptOptional(invoice.DepartmentId, ids)
                : null,
            headerAccessible ? invoice.SourceEntityTypeKey : null,
            headerAccessible
                ? FinanceResponseMapper.EncryptOptional(invoice.SourceEntityId, ids)
                : null,
            HasRedactedLines: hasRedacted,
            RedactedLinesAmount: redactedAmount,
            RedactedLinesCount: redactedLines.Count
        );
    }
}
