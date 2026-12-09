using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Seeding;

public partial class FinanceDevDataSeeder
{
    private static (Guid BranchId, Guid SiteId, Guid DeptId) ResolveAhlySeedScope(
        string docNumber,
        bool isInvoice
    )
    {
        var isMain = isInvoice
            ? docNumber is "INV-AHLY-2026-001" or "INV-AHLY-2026-002"
                || (docNumber.Length == 17 && (docNumber[^1] - '0') % 2 == 1)
            : docNumber == "PAY-AHLY-2026-001"
                || (docNumber.Length == 17 && (docNumber[^1] - '0') % 2 == 1);

        return isMain
            ? (
                DevSeedConstants.AhlyMainBranchId,
                DevSeedConstants.AhlyMainSiteId,
                DevSeedConstants.AhlyCoachingDeptId
            )
            : (
                DevSeedConstants.AhlyEastBranchId,
                DevSeedConstants.AhlyEastSiteId,
                DevSeedConstants.AhlyFinanceDeptId
            );
    }

    private static async Task<bool> EnsureAhlyBaselineOperationalScopeAsync(
        FinanceDbContext context,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var invoices = await context
            .CustomerInvoices.IgnoreQueryFilters()
            .Where(i =>
                i.TenantId == tenantId
                && !i.IsDeleted
                && i.InvoiceNumber.StartsWith("INV-AHLY-2026-")
                && i.InvoiceNumber != ConsolidatedInvoiceNumber
                && i.ScopeLevel == OperationalScopeLevel.Tenant
                && i.BranchId == null
                && i.SiteId == null
                && i.DepartmentId == null
                && i.FacilityResourceProfileId == null
            )
            .ToListAsync(ct);

        var changed = false;
        var map = new Dictionary<Guid, (Guid BranchId, Guid SiteId, Guid DeptId)>();
        foreach (var inv in invoices)
        {
            var coords = ResolveAhlySeedScope(inv.InvoiceNumber, isInvoice: true);
            inv.ScopeLevel = OperationalScopeLevel.Branch;
            inv.BranchId = coords.BranchId;
            inv.SiteId = coords.SiteId;
            inv.DepartmentId = coords.DeptId;
            map[inv.Id] = coords;
            changed = true;
        }

        if (map.Count > 0)
        {
            var lines = await context
                .CustomerInvoiceLines.IgnoreQueryFilters()
                .Where(l =>
                    l.TenantId == tenantId
                    && map.Keys.Contains(l.InvoiceId)
                    && l.ScopeLevel == OperationalScopeLevel.Tenant
                    && l.BranchId == null
                )
                .ToListAsync(ct);
            foreach (var line in lines)
            {
                var coords = map[line.InvoiceId];
                line.ScopeLevel = OperationalScopeLevel.Branch;
                line.BranchId = coords.BranchId;
                line.SiteId = coords.SiteId;
                line.DepartmentId = coords.DeptId;
            }
        }

        var payments = await context
            .RecordedPayments.IgnoreQueryFilters()
            .Where(p =>
                p.TenantId == tenantId
                && !p.IsDeleted
                && p.PaymentNumber.StartsWith("PAY-AHLY-2026-")
                && p.PaymentNumber != ConsolidatedPaymentNumber
                && p.ScopeLevel == OperationalScopeLevel.Tenant
                && p.BranchId == null
                && p.SiteId == null
                && p.DepartmentId == null
                && p.FacilityResourceProfileId == null
            )
            .ToListAsync(ct);
        foreach (var pay in payments)
        {
            var coords = ResolveAhlySeedScope(pay.PaymentNumber, isInvoice: false);
            pay.ScopeLevel = OperationalScopeLevel.Branch;
            pay.BranchId = coords.BranchId;
            pay.SiteId = coords.SiteId;
            pay.DepartmentId = coords.DeptId;
            changed = true;
        }

        return changed;
    }
}
