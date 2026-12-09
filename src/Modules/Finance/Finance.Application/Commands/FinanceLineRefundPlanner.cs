using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Finance.Application.Authorization;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;

namespace Finance.Application.Commands;

internal static partial class FinanceLineSettlementHelper
{
    public static async Task<Result<IReadOnlyList<LineRefundPlan>>> PlanRefundsAsync(
        Guid tenantId,
        RecordedPayment payment,
        CustomerInvoice invoice,
        decimal totalAmount,
        IReadOnlyList<FinanceHandlerSupport.DecodedLineAttribution>? explicitLines,
        ICustomerInvoiceLineRepository? lineRepo,
        IPaymentAllocationRepository allocations,
        IPaymentRefundRepository refunds,
        IPaymentAllocationLineRepository? allocationLines,
        IPaymentRefundLineRepository? refundLines,
        FinanceOperationalScopeGuard scope,
        ILocalizer l,
        CancellationToken ct
    )
    {
        var lines = await LoadActiveLinesAsync(tenantId, invoice.Id, lineRepo, ct);

        if (explicitLines is { Count: > 0 })
        {
            if (invoice.ScopeLevel != OperationalScopeLevel.Consolidated)
            {
                var headerAccess = await scope.EnsureCanAccessInvoiceHeaderAsync(
                    tenantId,
                    invoice,
                    ct
                );
                if (!headerAccess.IsSuccess)
                    return headerAccess.Error;
            }

            var (pairAllocatedByLine, pairRefundedByLine, hasPairLineLedger) =
                await LoadPairLineTotalsAsync(
                    payment.Id,
                    invoice.Id,
                    allocations,
                    refunds,
                    allocationLines,
                    refundLines,
                    ct
                );

            var byId = lines.ToDictionary(x => x.Id);
            var plans = new List<LineRefundPlan>(explicitLines.Count);
            foreach (var item in explicitLines)
            {
                if (!byId.TryGetValue(item.InvoiceLineId, out var line))
                    return Error.NotFound(ErrorCodes.NotFound, l["finance.recordNotFound"]);

                var eff = FinanceOperationalScopeGuard.ResolveEffectiveLineScope(invoice, line);
                var lineAccess = await scope.EnsureCanAccessScopeAsync(
                    tenantId,
                    eff.BranchId,
                    eff.SiteId,
                    eff.DepartmentId,
                    eff.FacilityResourceProfileId,
                    eff.SchedulableResourceId,
                    ct
                );
                if (!lineAccess.IsSuccess)
                    return lineAccess.Error;

                var paymentLineConsistency = ValidatePaymentMatchesLineScope(payment, eff, l);
                if (!paymentLineConsistency.IsSuccess)
                    return paymentLineConsistency.Error;

                var lineNetSettled = Math.Max(line.AllocatedAmount - line.RefundedAmount, 0m);
                if (item.Amount > lineNetSettled)
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        l["finance.lineAttributionExceedsBalance"]
                    );

                if (hasPairLineLedger)
                {
                    pairAllocatedByLine.TryGetValue(line.Id, out var allocOnLine);
                    pairRefundedByLine.TryGetValue(line.Id, out var refOnLine);
                    if (item.Amount > Math.Max(allocOnLine - refOnLine, 0m))
                        return Error.Conflict(
                            ErrorCodes.OperationConflict,
                            l["finance.lineAttributionExceedsBalance"]
                        );
                }

                plans.Add(new LineRefundPlan(line, item.Amount, eff));
            }

            return plans;
        }

        var invoiceScope = await scope.EnsureCanAccessInvoiceHeaderAsync(tenantId, invoice, ct);
        if (!invoiceScope.IsSuccess)
            return invoiceScope.Error;

        foreach (var line in lines)
        {
            var access = await scope.EnsureCanAccessLineAsync(tenantId, invoice, line, ct);
            if (!access.IsSuccess)
                return access.Error;
        }

        var (autoPairAllocated, autoPairRefunded, autoHasPairLedger) =
            await LoadPairLineTotalsAsync(
                payment.Id,
                invoice.Id,
                allocations,
                refunds,
                allocationLines,
                refundLines,
                ct
            );

        var autoPlans = new List<LineRefundPlan>();
        var remaining = totalAmount;
        var sawScopeMismatch = false;
        foreach (var line in lines)
        {
            if (remaining <= 0m)
                break;

            var settled = Math.Max(line.AllocatedAmount - line.RefundedAmount, 0m);
            if (autoHasPairLedger)
            {
                autoPairAllocated.TryGetValue(line.Id, out var allocOnLine);
                autoPairRefunded.TryGetValue(line.Id, out var refOnLine);
                settled = Math.Min(settled, Math.Max(allocOnLine - refOnLine, 0m));
            }
            if (settled <= 0m)
                continue;

            var eff = FinanceOperationalScopeGuard.ResolveEffectiveLineScope(invoice, line);
            if (!ValidatePaymentMatchesLineScope(payment, eff, l).IsSuccess)
            {
                sawScopeMismatch = true;
                continue;
            }

            var take = Math.Min(remaining, settled);
            autoPlans.Add(new LineRefundPlan(line, take, eff));
            remaining -= take;
        }

        if (lines.Count > 0 && remaining > 0m)
        {
            return sawScopeMismatch
                ? Error.Validation(ErrorCodes.InvalidFormat, l["finance.resourceProfileMismatch"])
                : Error.Conflict(
                    ErrorCodes.OperationConflict,
                    l["finance.lineAttributionExceedsBalance"]
                );
        }

        return autoPlans;
    }

    private static async Task<(
        Dictionary<Guid, decimal> Allocated,
        Dictionary<Guid, decimal> Refunded,
        bool HasPairLineLedger
    )> LoadPairLineTotalsAsync(
        Guid paymentId,
        Guid invoiceId,
        IPaymentAllocationRepository allocations,
        IPaymentRefundRepository refunds,
        IPaymentAllocationLineRepository? allocationLines,
        IPaymentRefundLineRepository? refundLines,
        CancellationToken ct
    )
    {
        var allocatedMap = new Dictionary<Guid, decimal>();
        var refundedMap = new Dictionary<Guid, decimal>();
        if (allocationLines is null)
            return (allocatedMap, refundedMap, false);

        var pairAllocIds = (await allocations.GetByPaymentIdAsync(paymentId, ct))
            .Where(a => !a.IsDeleted && a.InvoiceId == invoiceId)
            .Select(a => a.Id)
            .ToArray();
        if (pairAllocIds.Length == 0)
            return (allocatedMap, refundedMap, false);

        var allocLineRows = (await allocationLines.GetByAllocationIdsAsync(pairAllocIds, ct))
            .Where(l => !l.IsDeleted)
            .ToArray();
        if (allocLineRows.Length == 0)
            return (allocatedMap, refundedMap, false);

        foreach (var row in allocLineRows)
        {
            allocatedMap[row.CustomerInvoiceLineId] =
                allocatedMap.GetValueOrDefault(row.CustomerInvoiceLineId) + row.Amount;
        }

        if (refundLines is not null)
        {
            var pairRefundIds = (await refunds.GetByRecordedPaymentIdAsync(paymentId, ct))
                .Where(r => !r.IsDeleted && r.CustomerInvoiceId == invoiceId)
                .Select(r => r.Id)
                .ToArray();
            if (pairRefundIds.Length > 0)
            {
                foreach (
                    var row in (await refundLines.GetByRefundIdsAsync(pairRefundIds, ct)).Where(l =>
                        !l.IsDeleted
                    )
                )
                {
                    refundedMap[row.CustomerInvoiceLineId] =
                        refundedMap.GetValueOrDefault(row.CustomerInvoiceLineId) + row.Amount;
                }
            }
        }

        return (allocatedMap, refundedMap, true);
    }
}
