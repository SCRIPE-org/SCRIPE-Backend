using Core.Application.Abstractions;
using Core.Domain.Enums;
using Finance.Domain.Entities;

namespace Finance.Application.EventHandlers;

/// <summary>
/// Maps confirmed CatalogPricing snapshot lines to Finance invoice lines.
/// </summary>
public sealed partial class MaterializeReservationReceivableHandler
{
    private static CustomerInvoiceLine ToInvoiceLine(
        ConfirmedPriceSnapshotLine source,
        CustomerInvoice invoice,
        Guid tenantId,
        OperationalScopeLevel scopeLevel,
        Guid? branchId,
        Guid? siteId,
        Guid? departmentId,
        Guid? profileId,
        string sourceEntityTypeKey,
        Guid sourceEntityId
    )
    {
        var lineType = source.Kind switch
        {
            CommercialSnapshotLineKind.Discount => InvoiceLineType.Discount,
            CommercialSnapshotLineKind.Tax => InvoiceLineType.Tax,
            CommercialSnapshotLineKind.RoundingAdjustment => InvoiceLineType.Adjustment,
            CommercialSnapshotLineKind.ManualAdjustment => InvoiceLineType.Adjustment,
            _ => InvoiceLineType.Charge,
        };

        var unitAmount = 0m;
        var discountAmount = 0m;
        var taxAmount = 0m;
        switch (source.Kind)
        {
            case CommercialSnapshotLineKind.Discount:
                discountAmount = Math.Abs(source.Amount);
                break;
            case CommercialSnapshotLineKind.Tax:
                taxAmount = source.Amount;
                break;
            default:
                if (source.Amount >= 0m)
                    unitAmount = source.Amount;
                else
                    discountAmount = Math.Abs(source.Amount);
                break;
        }

        return new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            InvoiceId = invoice.Id,
            Description = source.Description,
            LineType = lineType,
            Quantity = 1m,
            UnitAmount = unitAmount,
            DiscountAmount = discountAmount,
            TaxAmount = taxAmount,
            TotalAmount = source.Amount,
            SortOrder = source.SortOrder,
            PriceSnapshotLineId = source.PriceSnapshotLineId,
            ScopeLevel = scopeLevel,
            BranchId = branchId,
            SiteId = siteId,
            DepartmentId = departmentId,
            FacilityResourceProfileId = profileId,
            SourceEntityTypeKey = sourceEntityTypeKey,
            SourceEntityId = sourceEntityId,
        };
    }
}
