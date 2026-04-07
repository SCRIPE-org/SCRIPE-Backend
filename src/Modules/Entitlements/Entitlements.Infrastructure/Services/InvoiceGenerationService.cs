using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Invoice generation service — creates platform and tenant-scoped invoices
/// with line items based on subscription or plan billing cycles.
/// </summary>
public class InvoiceGenerationService
{
    private readonly EntitlementsDbContext _db;
    private readonly ILogger<InvoiceGenerationService> _logger;

    public InvoiceGenerationService(
        EntitlementsDbContext db,
        ILogger<InvoiceGenerationService> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>Generate a platform invoice for a tenant subscription.</summary>
    public async Task<Invoice> GeneratePlatformInvoiceAsync(
        TenantSubscription subscription, CancellationToken ct = default)
    {
        var invoiceNumber = await GenerateInvoiceNumberAsync("PLT", ct);

        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            TenantId = subscription.TenantId,
            InvoiceNumber = invoiceNumber,
            Scope = InvoiceScope.Platform,
            Status = InvoiceStatus.Finalized,
            IssueDate = DateTime.UtcNow,
            DueDate = DateTime.UtcNow.AddDays(30),
            Currency = subscription.Currency,
            Subtotal = subscription.TotalAmount,
            TaxAmount = 0, // Tax integrated via Stripe Tax
            TotalAmount = subscription.TotalAmount,
            Notes = $"Platform subscription invoice for edition: {subscription.Edition?.Name ?? "N/A"}",
        };

        // Line item for the subscription
        invoice.LineItems.Add(new InvoiceLineItem
        {
            Id = Guid.NewGuid(),
            InvoiceId = invoice.Id,
            Description = $"Subscription: {subscription.Edition?.Name ?? "Edition"} ({subscription.Type})",
            Quantity = 1,
            UnitPrice = subscription.BaseAmount,
            LineTotal = subscription.BaseAmount,
            EditionName = subscription.Edition?.Name,
        });

        // Add adjustment line item if applicable
        if (subscription.AdjustmentAmount != 0)
        {
            invoice.LineItems.Add(new InvoiceLineItem
            {
                Id = Guid.NewGuid(),
                InvoiceId = invoice.Id,
                Description = "Price adjustment / Discount",
                Quantity = 1,
                UnitPrice = subscription.AdjustmentAmount,
                LineTotal = subscription.AdjustmentAmount,
            });
        }

        _db.Invoices.Add(invoice);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Generated platform invoice {InvoiceNumber} for tenant {TenantId}, amount: {Amount} {Currency}",
            invoiceNumber, subscription.TenantId, invoice.TotalAmount, invoice.Currency);

        return invoice;
    }

    /// <summary>Generate a tenant-scoped invoice for a user subscription (Stripe Connect).</summary>
    public async Task<Invoice> GenerateTenantInvoiceAsync(
        UserSubscription userSubscription, CancellationToken ct = default)
    {
        var plan = await _db.TenantPlans
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == userSubscription.TenantPlanId, ct);

        var invoiceNumber = await GenerateInvoiceNumberAsync("TNT", ct);

        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            TenantId = userSubscription.TenantId,
            InvoiceNumber = invoiceNumber,
            Scope = InvoiceScope.Tenant,
            Status = InvoiceStatus.Finalized,
            IssueDate = DateTime.UtcNow,
            DueDate = DateTime.UtcNow.AddDays(30),
            Currency = plan?.Currency ?? Currency.USD,
            Subtotal = plan?.Price ?? 0,
            TaxAmount = 0,
            TotalAmount = plan?.Price ?? 0,
            Notes = $"User subscription invoice for plan: {plan?.Name ?? "N/A"}",
        };

        invoice.LineItems.Add(new InvoiceLineItem
        {
            Id = Guid.NewGuid(),
            InvoiceId = invoice.Id,
            Description = $"Plan: {plan?.Name ?? "Plan"} ({plan?.BillingCycle})",
            Quantity = 1,
            UnitPrice = plan?.Price ?? 0,
            LineTotal = plan?.Price ?? 0,
            PlanName = plan?.Name,
        });

        _db.Invoices.Add(invoice);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Generated tenant invoice {InvoiceNumber} for user {UserId} on plan {PlanName}",
            invoiceNumber, userSubscription.UserId, plan?.Name);

        return invoice;
    }

    private async Task<string> GenerateInvoiceNumberAsync(string prefix, CancellationToken ct)
    {
        var today = DateTime.UtcNow;
        var datePrefix = $"{prefix}-{today:yyyyMMdd}";

        var todayCount = await _db.Invoices
            .CountAsync(i => i.InvoiceNumber.StartsWith(datePrefix), ct);

        return $"{datePrefix}-{(todayCount + 1):D4}";
    }
}
