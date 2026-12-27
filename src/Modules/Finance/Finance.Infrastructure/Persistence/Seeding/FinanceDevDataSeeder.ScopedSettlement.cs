using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Finance.Infrastructure.Persistence.Seeding;

public partial class FinanceDevDataSeeder
{
    private const string ConsolidatedInvoiceNumber = "INV-AHLY-2026-CONSOL-001";
    private const string ConsolidatedPaymentNumber = "PAY-AHLY-2026-CONSOL-001";
    private const string ConsolidatedPaymentKey = "seed-pay-ahly-consol-001";
    private const string ConsolidatedAllocKey = "seed-alloc-ahly-consol-001";
    private const string ConsolidatedReceiptKey = "seed-rec-ahly-consol-001";
    private const string ConsolidatedRefundKey = "seed-ref-ahly-consol-001";

    private static async Task SeedScopedEnterpriseSettlementAsync(
        FinanceDbContext context,
        ILogger logger,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var tenantId = DevSeedConstants.AhlyTenantId;
        var changed = await EnsureAhlyBaselineOperationalScopeAsync(context, tenantId, ct);

        var invoice = await context
            .CustomerInvoices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                i => i.TenantId == tenantId && i.InvoiceNumber == ConsolidatedInvoiceNumber,
                ct
            );
        if (invoice is null)
        {
            invoice = new CustomerInvoice
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                InvoiceNumber = ConsolidatedInvoiceNumber,
                Status = InvoiceStatus.PartiallyPaid,
                CustomerContactId = DevSeedConstants.VendorProSportContactId,
                PayerContactId = DevSeedConstants.VendorProSportContactId,
                CurrencyCode = "EGP",
                SubtotalAmount = 5000m,
                TotalAmount = 5000m,
                PaidAmount = 2900m,
                ScopeLevel = OperationalScopeLevel.Consolidated,
                IssuedAtUtc = utcNow.AddHours(-3),
                DueAtUtc = utcNow.AddDays(14),
                Source = "ManualEnterpriseOrder",
                SourceReference = "ENT-AHLY-CONSOL-2026-001",
                CreatedAt = utcNow.AddHours(-3),
            };
            await context.CustomerInvoices.AddAsync(invoice, ct);
            changed = true;
        }

        var existingLines = await context
            .CustomerInvoiceLines.IgnoreQueryFilters()
            .Where(l => l.TenantId == tenantId && l.InvoiceId == invoice.Id && !l.IsDeleted)
            .ToListAsync(ct);

        var lineMain = await EnsureConsolidatedLineAsync(
            context,
            existingLines,
            invoice,
            1,
            "Gezira HQ Executive Coaching & Corporate Retainer",
            3000m,
            2500m,
            400m,
            DevSeedConstants.AhlyMainBranchId,
            DevSeedConstants.AhlyMainSiteId,
            DevSeedConstants.AhlyCoachingDeptId,
            ct
        );
        var lineEast = await EnsureConsolidatedLineAsync(
            context,
            existingLines,
            invoice,
            2,
            "Nasr City Regional Academy Operations Retainer",
            2000m,
            1000m,
            200m,
            DevSeedConstants.AhlyEastBranchId,
            DevSeedConstants.AhlyEastSiteId,
            DevSeedConstants.AhlyFinanceDeptId,
            ct
        );
        changed |= lineMain.Added || lineEast.Added;

        var payment = await context
            .RecordedPayments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                p =>
                    p.TenantId == tenantId
                    && (
                        p.PaymentNumber == ConsolidatedPaymentNumber
                        || p.IdempotencyKey == ConsolidatedPaymentKey
                    ),
                ct
            );
        if (payment is null)
        {
            payment = new RecordedPayment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PaymentNumber = ConsolidatedPaymentNumber,
                Status = PaymentStatus.PartiallyAllocated,
                Method = PaymentMethod.BankTransfer,
                CurrencyCode = "EGP",
                Amount = 3500m,
                AllocatedAmount = 2900m,
                PayerContactId = DevSeedConstants.VendorProSportContactId,
                ScopeLevel = OperationalScopeLevel.Branch,
                BranchId = DevSeedConstants.AhlyMainBranchId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                DepartmentId = DevSeedConstants.AhlyFinanceDeptId,
                RecordedAtUtc = utcNow.AddHours(-2),
                RecordedByActorId = DevSeedConstants.AhlySuperUserId,
                IdempotencyKey = ConsolidatedPaymentKey,
                ExternalReference = "WIRE_CIB_ENT_2026001",
                Reason = "Cross-branch corporate settlement transfer",
                CreatedAt = utcNow.AddHours(-2),
            };
            await context.RecordedPayments.AddAsync(payment, ct);
            changed = true;
        }

        var allocation = await context
            .PaymentAllocations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                a => a.TenantId == tenantId && a.IdempotencyKey == ConsolidatedAllocKey,
                ct
            );
        if (allocation is null)
        {
            allocation = new PaymentAllocation
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PaymentId = payment.Id,
                InvoiceId = invoice.Id,
                Amount = 3500m,
                AllocatedAtUtc = utcNow.AddHours(-1),
                IdempotencyKey = ConsolidatedAllocKey,
                CreatedAt = utcNow.AddHours(-1),
            };
            await context.PaymentAllocations.AddAsync(allocation, ct);
            changed = true;
        }

        if (
            !await context
                .PaymentReceipts.IgnoreQueryFilters()
                .AnyAsync(
                    r => r.TenantId == tenantId && r.IdempotencyKey == ConsolidatedReceiptKey,
                    ct
                )
        )
        {
            await context.PaymentReceipts.AddAsync(
                new PaymentReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    RecordedPaymentId = payment.Id,
                    ReceiptNumber = "REC-AHLY-2026-CONSOL-001",
                    IdempotencyKey = ConsolidatedReceiptKey,
                    IssuedAtUtc = utcNow.AddMinutes(-45),
                    IssuedByActorId = DevSeedConstants.AhlySuperUserId,
                    AcknowledgementNotes = "Enterprise consolidated bank transfer acknowledged.",
                    CreatedAt = utcNow.AddMinutes(-45),
                },
                ct
            );
            changed = true;
        }

        var refund = await context
            .PaymentRefunds.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                r => r.TenantId == tenantId && r.IdempotencyKey == ConsolidatedRefundKey,
                ct
            );
        if (refund is null)
        {
            refund = new PaymentRefund
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                RecordedPaymentId = payment.Id,
                CustomerInvoiceId = invoice.Id,
                CurrencyCode = "EGP",
                Amount = 600m,
                IdempotencyKey = ConsolidatedRefundKey,
                Reason = "Partial corporate retainer schedule adjustment across branches.",
                RefundedAtUtc = utcNow.AddMinutes(-30),
                RefundedByActorId = DevSeedConstants.AhlySuperUserId,
                ExternalReference = "REF-AHLY-CONSOL-001",
                CreatedAt = utcNow.AddMinutes(-30),
            };
            await context.PaymentRefunds.AddAsync(refund, ct);
            changed = true;
        }

        changed |= await EnsureLineAttributionsAsync(
            context,
            tenantId,
            allocation,
            refund,
            lineMain.Line,
            lineEast.Line,
            ct
        );

        if (changed)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Seeded scoped cross-branch Finance settlement ({Invoice}) ✅",
                ConsolidatedInvoiceNumber
            );
        }
    }
}
