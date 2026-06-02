using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;  // IEntitlementsUnitOfWork
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Stripe;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Monthly commission invoice rollup job — the core of the Post-Billing commission model.
///
/// Runs on the 1st of every month at 02:00 UTC to collect platform commissions
/// from tenants who use PayPal or Paymob for user-to-tenant payments (Flow B).
///
/// Steps per tenant:
///   1. Find all Unbilled CommissionLedgerEntries
///   2. Create CommissionInvoice (Draft → Pending), group by currency
///   3. Mark all entries as Invoiced
///   4. Attempt auto-charge via the tenant's Stripe customer ID on file
///   5. On success → mark Paid immediately
///   6. On failure → leave Pending, set DueDate = Now + GraceDays, schedule retry
///
/// Threshold trigger (configurable):
///   If a tenant's unbilled commissions exceed the threshold mid-month (e.g. $50),
///   the job also runs immediately for that tenant (called by CommissionThresholdCheckJob).
///   Same logic; Trigger = CommissionInvoiceTrigger.Threshold instead of Monthly.
///
/// Schedule: 1st of every month at 02:00 UTC ("0 2 1 * *")
/// Threshold runs: daily at 01:00 UTC via CommissionThresholdCheckJob
/// Provider-agnostic: IAutoRegisteredJob (Native / Hangfire / Quartz).
/// </summary>
public sealed class CommissionInvoicingJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<CommissionInvoicingJob> _logger;

    // Platform config — commission invoice grace period before suspension
    private const int DefaultGraceDays = 7;
    private const int MaxAutoChargeAttempts = 3;

    public CommissionInvoicingJob(IServiceProvider serviceProvider, ILogger<CommissionInvoicingJob> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-commission-invoicing";
    public string CronExpression => "0 2 1 * *"; // 1st of every month at 02:00 UTC

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[{JobId}] Starting monthly commission invoice rollup...", JobId);

        using var scope = _serviceProvider.CreateScope();
        await RunRollupAsync(scope.ServiceProvider, CommissionInvoiceTrigger.Monthly, ct);
    }

    /// <summary>
    /// Core rollup logic — can be called by monthly schedule OR threshold trigger.
    /// </summary>
    public static async Task RunRollupAsync(
        IServiceProvider sp, CommissionInvoiceTrigger trigger, CancellationToken ct,
        Guid? specificTenantId = null)
    {
        var logger = sp.GetRequiredService<ILogger<CommissionInvoicingJob>>();
        var ledgerRepo = sp.GetRequiredService<ICommissionLedgerRepository>();
        var invoiceRepo = sp.GetRequiredService<ICommissionInvoiceRepository>();
        var subscriptionRepo = sp.GetRequiredService<ISubscriptionRepository>();
        var uow = sp.GetRequiredService<IEntitlementsUnitOfWork>();
        var emailSender = sp.GetRequiredService<IEmailSender>();
        var contactResolver = sp.GetRequiredService<ITenantAdminEmailResolver>();
        var urlResolver = sp.GetRequiredService<ITenantUrlResolver>();

        var allUnbilled = specificTenantId.HasValue
            ? await ledgerRepo.GetUnbilledByTenantAsync(specificTenantId.Value, ct)
            : await ledgerRepo.GetAllUnbilledAsync(ct);

        if (allUnbilled.Count == 0)
        {
            logger.LogInformation("No unbilled commissions found — nothing to invoice.");
            return;
        }

        // Group by tenant + currency (one invoice per tenant per currency)
        var tenantGroups = allUnbilled
            .GroupBy(e => new { e.TenantId, e.Currency })
            .ToList();

        var invoiceCount = 0;
        var chargedCount = 0;
        var pendingCount = 0;

        foreach (var group in tenantGroups)
        {
            try
            {
                var tenantId = group.Key.TenantId;
                var currency = group.Key.Currency;
                var entries = group.ToList();
                var totalCommission = entries.Sum(e => e.CommissionAmount);

                logger.LogInformation(
                    "Creating commission invoice for Tenant {TenantId}: {Amount} {Currency} ({Count} entries)",
                    tenantId, totalCommission, currency, entries.Count);

                // Step 1: Create commission invoice
                var periodStart = trigger == CommissionInvoiceTrigger.Monthly
                    ? new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(-1)
                    : allUnbilled.Min(e => e.CreatedAt);
                var periodEnd = DateTime.UtcNow;
                var seqNum = await invoiceRepo.GetNextSequenceNumberAsync(ct);
                var invoiceNumber = $"CINV-{DateTime.UtcNow:yyyy}-{seqNum:D5}";

                var invoice = new CommissionInvoice
                {
                    TenantId = tenantId,
                    InvoiceNumber = invoiceNumber,
                    SequenceNumber = seqNum,
                    PeriodStart = periodStart,
                    PeriodEnd = periodEnd,
                    TotalCommission = totalCommission,
                    Currency = currency,
                    Status = CommissionInvoiceStatus.Pending,
                    DueDate = DateTime.UtcNow.AddDays(DefaultGraceDays),
                    ChargeGateway = Core.Domain.Enums.PaymentGatewayType.Stripe,
                    Trigger = trigger,
                };

                await invoiceRepo.AddAsync(invoice, ct);
                await uow.SaveChangesAsync(ct); // Get invoice.Id for FK references

                // Step 2: Link ledger entries to invoice
                await ledgerRepo.MarkAsInvoicedAsync(entries.Select(e => e.Id), invoice.Id, ct);
                await uow.SaveChangesAsync(ct);

                invoiceCount++;

                // Step 3: Attempt immediate auto-charge via tenant's Stripe card
                var chargeResult = await AttemptAutoChargeAsync(
                    sp, invoice, tenantId, subscriptionRepo, invoiceRepo, uow, logger, ct);

                if (chargeResult)
                {
                    await ledgerRepo.MarkAsPaidAsync(entries.Select(e => e.Id), ct);
                    await uow.SaveChangesAsync(ct);
                    chargedCount++;

                    // Send paid receipt
                    await SendInvoiceEmailAsync("paid", invoice, contactResolver, emailSender, urlResolver, ct);
                }
                else
                {
                    pendingCount++;

                    // Notify tenant about the pending invoice
                    await SendInvoiceEmailAsync("created", invoice, contactResolver, emailSender, urlResolver, ct);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex,
                    "Error creating commission invoice for Tenant {TenantId} ({Currency})",
                    group.Key.TenantId, group.Key.Currency);
            }
        }

        logger.LogInformation(
            "[CommissionInvoicingJob] Complete. Invoices: {Total}, Auto-charged: {Charged}, Pending: {Pending}",
            invoiceCount, chargedCount, pendingCount);
    }

    private static async Task<bool> AttemptAutoChargeAsync(
        IServiceProvider sp, CommissionInvoice invoice, Guid tenantId,
        ISubscriptionRepository subscriptionRepo, ICommissionInvoiceRepository invoiceRepo,
        IEntitlementsUnitOfWork uow, ILogger logger, CancellationToken ct)
    {
        try
        {
            // Get the tenant's Stripe customer ID from their active platform subscription
            var activeSub = await subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
            if (activeSub is null || string.IsNullOrEmpty(activeSub.GatewayCustomerId))
            {
                logger.LogWarning(
                    "Cannot auto-charge Tenant {TenantId} — no active Stripe subscription or customer ID",
                    tenantId);
                return false;
            }

            // Only charge if Stripe is the payment gateway for their platform subscription
            if (activeSub.PaymentGateway != Core.Domain.Enums.PaymentGatewayType.Stripe)
            {
                logger.LogWarning(
                    "Tenant {TenantId} platform subscription uses {Gateway}, not Stripe — manual invoice will be sent",
                    tenantId, activeSub.PaymentGateway);
                return false;
            }

            var amountCents = (long)(invoice.TotalCommission * 100);
            var currency = invoice.Currency.ToString().ToLowerInvariant();

            var piService = new PaymentIntentService();
            var pi = await piService.CreateAsync(new PaymentIntentCreateOptions
            {
                Amount = amountCents,
                Currency = currency,
                Customer = activeSub.GatewayCustomerId,
                Description = $"Platform Commission — {invoice.InvoiceNumber} ({invoice.PeriodStart:MMM yyyy})",
                Metadata = new Dictionary<string, string>
                {
                    ["commission_invoice_id"] = invoice.Id.ToString(),
                    ["invoice_number"] = invoice.InvoiceNumber,
                    ["tenant_id"] = tenantId.ToString(),
                },
                OffSession = true,
                Confirm = true,
                PaymentMethodTypes = new List<string> { "card" },
            });

            if (pi.Status is "succeeded")
            {
                invoice.Status = CommissionInvoiceStatus.Paid;
                invoice.PaidAt = DateTime.UtcNow;
                invoice.ChargeGatewayTxId = pi.Id;
                invoice.AutoChargeAttempts++;
                invoice.LastChargeAttemptAt = DateTime.UtcNow;
                invoiceRepo.Update(invoice);
                await uow.SaveChangesAsync(ct);

                logger.LogInformation(
                    "Commission invoice {InvoiceNumber} auto-charged successfully (PI: {PiId})",
                    invoice.InvoiceNumber, pi.Id);

                return true;
            }

            // Payment requires further action (3DS etc) — fall to pending
            logger.LogWarning(
                "Commission auto-charge for {InvoiceNumber} requires action (Status: {Status})",
                invoice.InvoiceNumber, pi.Status);
        }
        catch (StripeException ex)
        {
            var declineCode = ex.StripeError?.DeclineCode ?? ex.StripeError?.Code ?? "unknown";
            logger.LogWarning(ex,
                "Stripe charge failed for commission invoice {InvoiceNumber}: {DeclineCode}",
                invoice.InvoiceNumber, declineCode);

            invoice.AutoChargeAttempts++;
            invoice.LastChargeAttemptAt = DateTime.UtcNow;
            invoice.LastChargeFailureReason = declineCode;
            invoice.NextRetryAt = DateTime.UtcNow.AddDays(3);
            invoiceRepo.Update(invoice);
            await uow.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Unexpected error during auto-charge for commission invoice {InvoiceNumber}",
                invoice.InvoiceNumber);
        }

        return false;
    }

    private static async Task SendInvoiceEmailAsync(
        string type, CommissionInvoice invoice,
        ITenantAdminEmailResolver contactResolver,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        CancellationToken ct)
    {
        try
        {
            var contact = await contactResolver.ResolveAsync(invoice.TenantId, ct);
            if (contact is null) return;

            var billingUrl = await urlResolver.GetTenantUrlAsync(
                invoice.TenantId, contact.TenantCode, "entitlements/commission-invoices", ct);

            var (subject, body) = type switch
            {
                "paid" => (
                    $"✅ Commission Invoice {invoice.InvoiceNumber} — Payment Confirmed",
                    BuildPaidReceiptEmail(contact.DisplayName, invoice, billingUrl)
                ),
                "created" => (
                    $"📋 New Commission Invoice {invoice.InvoiceNumber} — {invoice.TotalCommission:F2} {invoice.Currency} Due {invoice.DueDate:MMM d, yyyy}",
                    BuildInvoiceCreatedEmail(contact.DisplayName, invoice, billingUrl)
                ),
                _ => ("", "")
            };

            if (!string.IsNullOrEmpty(subject))
                await emailSender.SendEmailAsync(contact.Email, subject, body, ct);
        }
        catch (Exception ex)
        {
            var logger = new LoggerFactory().CreateLogger<CommissionInvoicingJob>();
            logger.LogWarning(ex, "Failed to send commission invoice email for {InvoiceId}", invoice.Id);
        }
    }

    private static string BuildPaidReceiptEmail(string adminName, CommissionInvoice invoice, string billingUrl) =>
        $"""
        <!DOCTYPE html>
        <html lang="en">
        <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
        <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Arial, sans-serif; background: #0f172a; padding: 0; margin: 0;">
          <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">
            <div style="background: linear-gradient(135deg, #10b981 0%, #059669 100%); border-radius: 16px 16px 0 0; padding: 40px 32px; text-align: center;">
              <h1 style="color: #ffffff; font-size: 24px; font-weight: 700; margin: 0;">✅ Payment Confirmed</h1>
              <p style="color: rgba(255,255,255,0.85); font-size: 14px; margin: 8px 0 0;">Commission Invoice {invoice.InvoiceNumber}</p>
            </div>
            <div style="background: #ffffff; padding: 36px 32px; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px;">
              <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 20px;">Hi <strong>{adminName}</strong>,</p>
              <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 20px;">
                Your platform commission payment of <strong style="color: #059669;">{invoice.TotalCommission:F2} {invoice.Currency}</strong>
                for the period {invoice.PeriodStart:MMM d} – {invoice.PeriodEnd:MMM d, yyyy} has been collected successfully.
              </p>
              <div style="background: #f0fdf4; border: 1px solid #bbf7d0; border-radius: 8px; padding: 16px 20px; margin: 0 0 24px;">
                <p style="color: #166534; font-size: 14px; margin: 0;"><strong>Invoice:</strong> {invoice.InvoiceNumber} &nbsp;|&nbsp; <strong>Amount:</strong> {invoice.TotalCommission:F2} {invoice.Currency}</p>
              </div>
              <div style="text-align: center;">
                <a href="{billingUrl}" style="display: inline-block; background: linear-gradient(135deg, #10b981, #059669); color: #fff; text-decoration: none; padding: 14px 32px; border-radius: 10px; font-weight: 600; font-size: 14px;">View Invoice Details →</a>
              </div>
            </div>
          </div>
        </body>
        </html>
        """;

    private static string BuildInvoiceCreatedEmail(string adminName, CommissionInvoice invoice, string billingUrl) =>
        $"""
        <!DOCTYPE html>
        <html lang="en">
        <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
        <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Arial, sans-serif; background: #0f172a; padding: 0; margin: 0;">
          <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">
            <div style="background: linear-gradient(135deg, #6366f1 0%, #4f46e5 100%); border-radius: 16px 16px 0 0; padding: 40px 32px; text-align: center;">
              <h1 style="color: #ffffff; font-size: 24px; font-weight: 700; margin: 0;">📋 New Commission Invoice</h1>
              <p style="color: rgba(255,255,255,0.85); font-size: 14px; margin: 8px 0 0;">{invoice.InvoiceNumber} — Due {invoice.DueDate:MMM d, yyyy}</p>
            </div>
            <div style="background: #ffffff; padding: 36px 32px; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px;">
              <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 20px;">Hi <strong>{adminName}</strong>,</p>
              <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 20px;">
                A platform commission invoice has been generated for the period
                {invoice.PeriodStart:MMM d} – {invoice.PeriodEnd:MMM d, yyyy}.
                The amount of <strong style="color: #4f46e5;">{invoice.TotalCommission:F2} {invoice.Currency}</strong>
                will be automatically charged to your payment method on file.
              </p>
              <div style="background: #eef2ff; border: 1px solid #c7d2fe; border-radius: 8px; padding: 16px 20px; margin: 0 0 24px;">
                <p style="color: #3730a3; font-size: 14px; margin: 0;">
                  Auto-charge will be attempted within 24 hours. Due date: <strong>{invoice.DueDate:MMM d, yyyy}</strong>
                </p>
              </div>
              <div style="text-align: center;">
                <a href="{billingUrl}" style="display: inline-block; background: linear-gradient(135deg, #6366f1, #4f46e5); color: #fff; text-decoration: none; padding: 14px 32px; border-radius: 10px; font-weight: 600; font-size: 14px;">View Invoice →</a>
              </div>
            </div>
          </div>
        </body>
        </html>
        """;
}
