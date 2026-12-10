using Core.Domain.Enums;
using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Seeding;

public partial class FinanceDevDataSeeder
{
    private static async Task<(CustomerInvoiceLine Line, bool Added)> EnsureConsolidatedLineAsync(
        FinanceDbContext context,
        List<CustomerInvoiceLine> existing,
        CustomerInvoice invoice,
        int sortOrder,
        string desc,
        decimal total,
        decimal allocated,
        decimal refunded,
        Guid branchId,
        Guid siteId,
        Guid deptId,
        CancellationToken ct
    )
    {
        var found = existing.FirstOrDefault(l => l.SortOrder == sortOrder);
        if (found is not null)
            return (found, false);

        var line = new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = invoice.TenantId,
            InvoiceId = invoice.Id,
            Description = desc,
            LineType = InvoiceLineType.Charge,
            Quantity = 1m,
            UnitAmount = total,
            TotalAmount = total,
            AllocatedAmount = allocated,
            RefundedAmount = refunded,
            ScopeLevel = OperationalScopeLevel.Branch,
            BranchId = branchId,
            SiteId = siteId,
            DepartmentId = deptId,
            SortOrder = sortOrder,
            CreatedAt = invoice.IssuedAtUtc,
        };
        await context.CustomerInvoiceLines.AddAsync(line, ct);
        return (line, true);
    }

    private static async Task<bool> EnsureLineAttributionsAsync(
        FinanceDbContext context,
        Guid tenantId,
        PaymentAllocation allocation,
        PaymentRefund refund,
        CustomerInvoiceLine lineMain,
        CustomerInvoiceLine lineEast,
        CancellationToken ct
    )
    {
        var added = false;
        foreach (var (line, amt) in new[] { (lineMain, 2500m), (lineEast, 1000m) })
        {
            if (
                await context
                    .PaymentAllocationLines.IgnoreQueryFilters()
                    .AnyAsync(
                        x =>
                            x.TenantId == tenantId
                            && x.PaymentAllocationId == allocation.Id
                            && x.CustomerInvoiceLineId == line.Id,
                        ct
                    )
            )
                continue;

            await context.PaymentAllocationLines.AddAsync(
                new PaymentAllocationLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PaymentAllocationId = allocation.Id,
                    CustomerInvoiceLineId = line.Id,
                    Amount = amt,
                    ScopeLevel = line.ScopeLevel,
                    BranchId = line.BranchId,
                    SiteId = line.SiteId,
                    DepartmentId = line.DepartmentId,
                    CreatedAt = allocation.AllocatedAtUtc,
                },
                ct
            );
            added = true;
        }

        foreach (var (line, amt) in new[] { (lineMain, 400m), (lineEast, 200m) })
        {
            if (
                await context
                    .PaymentRefundLines.IgnoreQueryFilters()
                    .AnyAsync(
                        x =>
                            x.TenantId == tenantId
                            && x.PaymentRefundId == refund.Id
                            && x.CustomerInvoiceLineId == line.Id,
                        ct
                    )
            )
                continue;

            await context.PaymentRefundLines.AddAsync(
                new PaymentRefundLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PaymentRefundId = refund.Id,
                    CustomerInvoiceLineId = line.Id,
                    Amount = amt,
                    ScopeLevel = line.ScopeLevel,
                    BranchId = line.BranchId,
                    SiteId = line.SiteId,
                    DepartmentId = line.DepartmentId,
                    CreatedAt = refund.RefundedAtUtc,
                },
                ct
            );
            added = true;
        }

        return added;
    }
}
