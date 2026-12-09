using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Finance.Application.Abstractions;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Commands;

public sealed partial class IssueCustomerInvoiceCommandHandler
{
    private async Task<Result<string>> SaveInvoiceAsync(
        Guid tenantId,
        Guid customerId,
        Guid payerId,
        string currency,
        (decimal Subtotal, decimal Discount, decimal Tax, decimal Total) totals,
        FinanceHandlerSupport.FinanceReferences refs,
        FinanceHandlerSupport.ResolvedScopeMetadata scope,
        IReadOnlyList<CalculatedLine> calculatedLines,
        IssueCustomerInvoiceCommand request,
        CancellationToken ct
    )
    {
        var normalizedKey = FinanceHandlerSupport.NormalizeOptional(request.IdempotencyKey, 120);
        var effectiveSourceReference = normalizedKey
            ?? FinanceHandlerSupport.NormalizeOptional(request.SourceReference, 200);

        if (normalizedKey is not null)
        {
            var existing = await _invoices.FindAsync(
                i => i.TenantId == tenantId && i.SourceReference == normalizedKey,
                ct
            );
            if (existing.Count > 0)
            {
                return await ReplayIntentMatchesAsync(
                    tenantId,
                    existing[0],
                    customerId,
                    payerId,
                    currency,
                    totals.Total,
                    refs,
                    scope,
                    calculatedLines,
                    ct
                )
                    ? Result.Replay(_ids.Encrypt(existing[0].Id))
                    : Error.Conflict(
                        ErrorCodes.OperationConflict,
                        _l["finance.paymentIdempotencyConflict"]
                    );
            }
        }

        var invoice = new CustomerInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            InvoiceNumber = await FinanceHandlerSupport.GenerateInvoiceNumberAsync(_invoices, ct),
            Status = InvoiceStatus.Issued,
            CustomerPartyId = customerId,
            PayerPartyId = payerId,
            ReservationId = refs.ReservationId,
            PriceSnapshotId = refs.PriceSnapshotId,
            SchedulableResourceId = refs.SchedulableResourceId,
            FacilityResourceProfileId = refs.FacilityResourceProfileId,
            ScopeLevel = scope.ScopeLevel,
            BranchId = scope.BranchId,
            SiteId = scope.SiteId,
            DepartmentId = scope.DepartmentId,
            SourceEntityTypeKey = scope.SourceEntityTypeKey,
            SourceEntityId = scope.SourceEntityId,
            CurrencyCode = currency,
            SubtotalAmount = totals.Subtotal,
            DiscountAmount = totals.Discount,
            TaxAmount = totals.Tax,
            TotalAmount = totals.Total,
            PaidAmount = 0m,
            IssuedAtUtc = DateTime.UtcNow,
            DueAtUtc = request.DueAtUtc,
            Source = FinanceHandlerSupport.NormalizeOptional(request.Source, 100),
            SourceReference = effectiveSourceReference,
        };

        await _invoices.AddAsync(invoice, ct);
        for (var index = 0; index < calculatedLines.Count; index++)
        {
            var line = calculatedLines[index];
            await _lines.AddAsync(
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    InvoiceId = invoice.Id,
                    Description = line.Description,
                    LineType = line.LineType,
                    Quantity = line.Quantity,
                    UnitAmount = line.UnitAmount,
                    DiscountAmount = line.DiscountAmount,
                    TaxAmount = line.TaxAmount,
                    TotalAmount = line.TotalAmount,
                    SortOrder = index + 1,
                    PriceSnapshotLineId = line.PriceSnapshotLineId,
                    ScopeLevel = line.ScopeLevel,
                    BranchId = line.BranchId,
                    SiteId = line.SiteId,
                    DepartmentId = line.DepartmentId,
                    FacilityResourceProfileId = line.FacilityResourceProfileId,
                    SourceEntityTypeKey = line.SourceEntityTypeKey,
                    SourceEntityId = line.SourceEntityId,
                },
                ct
            );
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
            when (_unitOfWork.IsUniqueConstraintViolation(
                    ex,
                    FinanceUniqueConstraint.CustomerInvoiceNumber
                )
            )
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l["finance.invoiceNumberConflict"]);
        }
        catch (DbUpdateException ex)
            when (_unitOfWork.IsUniqueConstraintViolation(
                    ex,
                    FinanceUniqueConstraint.CustomerInvoiceReservation
                )
            )
        {
            if (normalizedKey is not null)
            {
                var raced = await _invoices.FindAsync(
                    i => i.TenantId == tenantId && i.SourceReference == normalizedKey,
                    ct
                );
                if (
                    raced.Count > 0
                    && await ReplayIntentMatchesAsync(
                        tenantId,
                        raced[0],
                        customerId,
                        payerId,
                        currency,
                        totals.Total,
                        refs,
                        scope,
                        calculatedLines,
                        ct
                    )
                )
                    return Result.Replay(_ids.Encrypt(raced[0].Id));
            }

            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["finance.reservationInvoiceConflict"]
            );
        }

        _logger.LogInformation(
            "Finance invoice issued. InvoiceId={InvoiceId} TenantId={TenantId} ReservationId={ReservationId} PriceSnapshotId={PriceSnapshotId} Currency={Currency} TotalAmount={TotalAmount}",
            invoice.Id,
            tenantId,
            invoice.ReservationId,
            invoice.PriceSnapshotId,
            invoice.CurrencyCode,
            invoice.TotalAmount
        );

        return _ids.Encrypt(invoice.Id);
    }

    private async Task<bool> ReplayIntentMatchesAsync(
        Guid tenantId,
        CustomerInvoice existing,
        Guid customerPartyId,
        Guid payerPartyId,
        string currencyCode,
        decimal total,
        FinanceHandlerSupport.FinanceReferences refs,
        FinanceHandlerSupport.ResolvedScopeMetadata scope,
        IReadOnlyList<CalculatedLine> calculatedLines,
        CancellationToken ct
    )
    {
        if (
            !InvoiceIntentMatches(
                existing,
                customerPartyId,
                payerPartyId,
                currencyCode,
                total,
                refs,
                scope
            )
        )
        {
            return false;
        }

        if (
            existing.ScopeLevel != OperationalScopeLevel.Consolidated
            && !HasLineScopeOrProvenanceOverrides(calculatedLines, scope)
        )
        {
            return true;
        }

        var persisted = (await _lines.GetByInvoiceIdAsync(existing.Id, ct))
            .Where(l => !l.IsDeleted && l.TenantId == tenantId)
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Id)
            .ToList();
        if (persisted.Count != calculatedLines.Count)
            return false;

        for (var i = 0; i < calculatedLines.Count; i++)
        {
            var a = persisted[i];
            var b = calculatedLines[i];
            if (
                !string.Equals(a.Description, b.Description, StringComparison.Ordinal)
                || a.LineType != b.LineType
                || a.TotalAmount != b.TotalAmount
                || a.BranchId != b.BranchId
                || a.SiteId != b.SiteId
                || a.DepartmentId != b.DepartmentId
                || a.FacilityResourceProfileId != b.FacilityResourceProfileId
                || !string.Equals(
                    a.SourceEntityTypeKey,
                    b.SourceEntityTypeKey,
                    StringComparison.Ordinal
                )
                || a.SourceEntityId != b.SourceEntityId
            )
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasLineScopeOrProvenanceOverrides(
        IReadOnlyList<CalculatedLine> lines,
        FinanceHandlerSupport.ResolvedScopeMetadata headerScope
    ) =>
        lines.Any(l =>
            l.BranchId != headerScope.BranchId
            || l.SiteId != headerScope.SiteId
            || l.DepartmentId != headerScope.DepartmentId
            || l.FacilityResourceProfileId.HasValue
            || !string.Equals(
                l.SourceEntityTypeKey,
                headerScope.SourceEntityTypeKey,
                StringComparison.Ordinal
            )
            || l.SourceEntityId != headerScope.SourceEntityId
        );

    private static bool InvoiceIntentMatches(
        CustomerInvoice existing,
        Guid customerPartyId,
        Guid payerPartyId,
        string currencyCode,
        decimal total,
        FinanceHandlerSupport.FinanceReferences refs,
        FinanceHandlerSupport.ResolvedScopeMetadata scope
    ) =>
        existing.CustomerPartyId == customerPartyId
        && existing.PayerPartyId == payerPartyId
        && existing.ScopeLevel == scope.ScopeLevel
        && string.Equals(existing.CurrencyCode, currencyCode, StringComparison.OrdinalIgnoreCase)
        && existing.TotalAmount == total
        && existing.ReservationId == refs.ReservationId
        && existing.FacilityResourceProfileId == refs.FacilityResourceProfileId
        && existing.BranchId == scope.BranchId
        && existing.SiteId == scope.SiteId
        && existing.DepartmentId == scope.DepartmentId
        && string.Equals(
            existing.SourceEntityTypeKey,
            scope.SourceEntityTypeKey,
            StringComparison.Ordinal
        )
        && existing.SourceEntityId == scope.SourceEntityId;
}
