using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Finance.Application.Authorization;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;

namespace Finance.Application.Commands;

internal static partial class FinanceLineSettlementHelper
{
    public static async Task<Result<IReadOnlyList<LineAllocationPlan>>> PlanAllocationsAsync(
        Guid tenantId,
        RecordedPayment payment,
        CustomerInvoice invoice,
        decimal totalAmount,
        IReadOnlyList<FinanceHandlerSupport.DecodedLineAttribution>? explicitLines,
        ICustomerInvoiceLineRepository? lineRepo,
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

            var byId = lines.ToDictionary(x => x.Id);
            var plans = new List<LineAllocationPlan>(explicitLines.Count);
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

                if (line.OutstandingAmount < item.Amount)
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        l["finance.lineAttributionExceedsBalance"]
                    );

                plans.Add(new LineAllocationPlan(line, item.Amount, eff));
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

        var autoPlans = new List<LineAllocationPlan>();
        var remaining = totalAmount;
        var sawScopeMismatch = false;
        foreach (var line in lines)
        {
            if (remaining <= 0m)
                break;

            var avail = line.OutstandingAmount;
            if (avail <= 0m)
                continue;

            var eff = FinanceOperationalScopeGuard.ResolveEffectiveLineScope(invoice, line);
            if (!ValidatePaymentMatchesLineScope(payment, eff, l).IsSuccess)
            {
                sawScopeMismatch = true;
                continue;
            }

            var take = Math.Min(remaining, avail);
            autoPlans.Add(new LineAllocationPlan(line, take, eff));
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

    public static bool ExplicitLinesMatchPersisted(
        IReadOnlyList<FinanceHandlerSupport.DecodedLineAttribution>? requested,
        IReadOnlyList<(Guid LineId, decimal Amount)> persisted
    )
    {
        if (requested is null || requested.Count == 0)
            return true;
        if (persisted.Count != requested.Count)
            return false;

        var map = persisted.ToDictionary(x => x.LineId, x => x.Amount);
        return requested.All(r => map.TryGetValue(r.InvoiceLineId, out var amt) && amt == r.Amount);
    }

    private static Result ValidatePaymentMatchesLineScope(
        RecordedPayment payment,
        EffectiveScopeCoordinates eff,
        ILocalizer l
    )
    {
        if (
            (
                payment.FacilityResourceProfileId.HasValue
                && eff.FacilityResourceProfileId.HasValue
                && payment.FacilityResourceProfileId != eff.FacilityResourceProfileId
            )
            || (
                payment.BranchId.HasValue
                && eff.BranchId.HasValue
                && payment.BranchId != eff.BranchId
            )
        )
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["finance.resourceProfileMismatch"]);
        }

        return Result.Success();
    }

    private static async Task<List<CustomerInvoiceLine>> LoadActiveLinesAsync(
        Guid tenantId,
        Guid invoiceId,
        ICustomerInvoiceLineRepository? lineRepo,
        CancellationToken ct
    ) =>
        lineRepo is null
            ? []
            : (await lineRepo.GetByInvoiceIdAsync(invoiceId, ct))
                .Where(l => !l.IsDeleted && l.TenantId == tenantId)
                .OrderBy(l => l.SortOrder)
                .ThenBy(l => l.Id)
                .ToList();

    internal sealed class LineAllocationPlan(
        CustomerInvoiceLine line,
        decimal amount,
        EffectiveScopeCoordinates effectiveScope
    )
    {
        public CustomerInvoiceLine Line => line;
        public decimal Amount => amount;
        public EffectiveScopeCoordinates EffectiveScope => effectiveScope;
    }

    internal sealed class LineRefundPlan(
        CustomerInvoiceLine line,
        decimal amount,
        EffectiveScopeCoordinates effectiveScope
    )
    {
        public CustomerInvoiceLine Line => line;
        public decimal Amount => amount;
        public EffectiveScopeCoordinates EffectiveScope => effectiveScope;
    }
}
