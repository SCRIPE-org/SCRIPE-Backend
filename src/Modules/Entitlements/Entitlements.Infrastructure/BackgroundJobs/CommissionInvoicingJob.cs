
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Emails;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;  // IEntitlementsUnitOfWork
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Stripe;
using static Core.Application.Emails.ScripeEmailTheme;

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

            var amount = invoice.TotalCommission;
            var currency = invoice.Currency.ToString().ToUpperInvariant();

            // ── PATH A: Stripe Auto-Charge ──────────────────────
            if (activeSub.PaymentGateway == Core.Domain.Enums.PaymentGatewayType.Stripe)
            {
                var amountCents = (long)(amount * 100);
                var piService = new PaymentIntentService();
                var pi = await piService.CreateAsync(new PaymentIntentCreateOptions
                {
                    Amount = amountCents,
                    Currency = currency.ToLowerInvariant(),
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
                }, cancellationToken: ct);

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
                        "Commission invoice {InvoiceNumber} auto-charged successfully via Stripe (PI: {PiId})",
                        invoice.InvoiceNumber, pi.Id);

                    return true;
                }
                logger.LogWarning(
                    "Stripe commission auto-charge for {InvoiceNumber} requires action (Status: {Status})",
                    invoice.InvoiceNumber, pi.Status);
                return false;
            }

            // ── PATH B: Paymob Auto-Charge ──────────────────────
            if (activeSub.PaymentGateway == Core.Domain.Enums.PaymentGatewayType.Paymob)
            {
                var paymobHttp = sp.GetRequiredService<Entitlements.Infrastructure.Payment.PaymobPlatformCharger>();
                
                // Resolve currency decimals
                var decimals = currency is "BHD" or "KWD" or "OMR" or "JOD" ? 3 : (currency is "JPY" or "KRW" ? 0 : 2);
                var amountCents = (long)(amount * (decimal)Math.Pow(10, decimals));

                logger.LogInformation(
                    "Attempting Paymob token charge for commission invoice {InvoiceNumber} (Tenant: {TenantId}, Amount: {AmountCents} {Currency})",
                    invoice.InvoiceNumber, tenantId, amountCents, currency);

                var result = await paymobHttp.ChargeTokenAsync(activeSub.GatewayCustomerId, amountCents, currency, ct);

                if (result.Success)
                {
                    invoice.Status = CommissionInvoiceStatus.Paid;
                    invoice.PaidAt = DateTime.UtcNow;
                    invoice.ChargeGatewayTxId = result.TransactionId;
                    invoice.AutoChargeAttempts++;
                    invoice.LastChargeAttemptAt = DateTime.UtcNow;
                    invoiceRepo.Update(invoice);
                    await uow.SaveChangesAsync(ct);

                    logger.LogInformation(
                        "Commission invoice {InvoiceNumber} auto-charged successfully via Paymob (Tx: {TxId})",
                        invoice.InvoiceNumber, result.TransactionId);

                    return true;
                }

                logger.LogWarning(
                    "Paymob commission charge failed for invoice {InvoiceNumber}: {Reason}",
                    invoice.InvoiceNumber, result.FailureReason);

                invoice.AutoChargeAttempts++;
                invoice.LastChargeAttemptAt = DateTime.UtcNow;
                invoice.LastChargeFailureReason = result.FailureReason;
                invoice.NextRetryAt = DateTime.UtcNow.AddDays(3);
                invoiceRepo.Update(invoice);
                await uow.SaveChangesAsync(ct);
                return false;
            }

            logger.LogWarning(
                "Tenant {TenantId} platform subscription uses unsupported auto-charge gateway: {Gateway}",
                tenantId, activeSub.PaymentGateway);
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
            var logoUrl = ScripeEmailTheme.LogoUrl(urlResolver.GetPlatformUrl(""));

            var (subject, body) = type switch
            {
                "paid" => (
                    $"✅ Commission Invoice {invoice.InvoiceNumber} — Payment Confirmed",
                    BuildPaidReceiptEmail(contact.DisplayName, invoice, billingUrl, logoUrl)
                ),
                "created" => (
                    $"📋 New Commission Invoice {invoice.InvoiceNumber} — {invoice.TotalCommission:F2} {invoice.Currency} Due {invoice.DueDate:MMM d, yyyy}",
                    BuildInvoiceCreatedEmail(contact.DisplayName, invoice, billingUrl, logoUrl)
                ),
                _ => ("", "")
            };

            if (!string.IsNullOrEmpty(subject))
                await emailSender.ForRole(EmailSenderRole.Billing).SendEmailAsync(contact.Email, subject, body, ct);
        }
        catch (Exception ex)
        {
            var logger = new LoggerFactory().CreateLogger<CommissionInvoicingJob>();
            logger.LogWarning(ex, "Failed to send commission invoice email for {InvoiceId}", invoice.Id);
        }
    }

    private static string BuildPaidReceiptEmail(
        string adminName, CommissionInvoice invoice, string billingUrl, string? logoUrl)
    {
        var content =
            P($"Hi {Strong(adminName)},")
            + P($"Your platform commission payment of {Em($"{invoice.TotalCommission:F2} {invoice.Currency}")} for the period {invoice.PeriodStart:MMM d} – {invoice.PeriodEnd:MMM d, yyyy} has been collected successfully.")
            + Card(Rows(
                Row("Invoice", invoice.InvoiceNumber),
                Row("Amount", $"{invoice.TotalCommission:F2} {invoice.Currency}", highlight: true),
                Row("Status", Badge("✓ Paid", EmailTone.Success))),
                "Payment Summary")
            + Button(billingUrl, "View Invoice Details →", EmailTone.Success);

        return Page(
            "Payment confirmed ✅",
            $"Commission Invoice {invoice.InvoiceNumber}",
            content,
            logoUrl,
            preheader: $"Commission invoice {invoice.InvoiceNumber} paid — thank you.");
    }

    private static string BuildInvoiceCreatedEmail(
        string adminName, CommissionInvoice invoice, string billingUrl, string? logoUrl)
    {
        var content =
            P($"Hi {Strong(adminName)},")
            + P($"A platform commission invoice has been generated for the period {invoice.PeriodStart:MMM d} – {invoice.PeriodEnd:MMM d, yyyy}. The amount of {Em($"{invoice.TotalCommission:F2} {invoice.Currency}")} will be automatically charged to your payment method on file.")
            + Card(Rows(
                Row("Invoice", invoice.InvoiceNumber),
                Row("Period", $"{invoice.PeriodStart:MMM d} – {invoice.PeriodEnd:MMM d, yyyy}"),
                Row("Due Date", $"{invoice.DueDate:MMM d, yyyy}"),
                Row("Amount", $"{invoice.TotalCommission:F2} {invoice.Currency}", highlight: true)),
                "Invoice Summary")
            + Callout($"Auto-charge will be attempted within 24 hours. Due date: <strong>{invoice.DueDate:MMM d, yyyy}</strong>.", EmailTone.Info)
            + Button(billingUrl, "View Invoice →");

        return Page(
            "New commission invoice 📋",
            $"{invoice.InvoiceNumber} — due {invoice.DueDate:MMM d, yyyy}",
            content,
            logoUrl,
            preheader: $"Commission invoice {invoice.InvoiceNumber}: {invoice.TotalCommission:F2} {invoice.Currency} due {invoice.DueDate:MMM d, yyyy}.");
    }
}
