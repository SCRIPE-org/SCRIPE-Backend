
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;  // IEntitlementsUnitOfWork
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using AstraFlow.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Stripe;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily retry job for failed commission invoice auto-charges.
///
/// Picks up all Pending CommissionInvoices where:
///   - AutoChargeAttempts &lt; MaxAutoChargeAttempts (3)
///   - NextRetryAt &lt;= DateTime.UtcNow
///
/// Retry schedule (exponential backoff):
///   Attempt 1 → 1 day after initial failure
///   Attempt 2 → 3 days after attempt 1
///   Attempt 3 → 7 days after attempt 2
///
/// After 3 failed attempts + past DueDate:
///   → Status = Overdue
///   → Dispatch CommissionInvoiceOverdueEvent
///   → Identity module handler suspends the tenant
///
/// Threshold Check (also runs here):
///   Checks all tenants for unbilled commissions exceeding the configured threshold
///   (ConnectPlatformSettings.CommissionThresholdAmount, default $50).
///   If exceeded → triggers CommissionInvoicingJob.RunRollupAsync for that tenant.
///
/// Schedule: Daily at 06:00 UTC ("0 6 * * *")
/// Provider-agnostic: IAutoRegisteredJob.
/// </summary>
public sealed class CommissionAutoChargeJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<CommissionAutoChargeJob> _logger;

    private const int MaxAutoChargeAttempts = 3;
    private static readonly int[] RetryIntervalsDays = [1, 3, 7];

    public CommissionAutoChargeJob(IServiceProvider serviceProvider, ILogger<CommissionAutoChargeJob> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-commission-auto-charge";
    public string CronExpression => "0 6 * * *"; // Daily at 06:00 UTC

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[{JobId}] Starting commission auto-charge retry + threshold check...", JobId);

        using var scope = _serviceProvider.CreateScope();
        var sp = scope.ServiceProvider;

        await RetryFailedInvoicesAsync(sp, ct);
        await CheckCommissionThresholdsAsync(sp, ct);
    }

    private async Task RetryFailedInvoicesAsync(IServiceProvider sp, CancellationToken ct)
    {
        var invoiceRepo = sp.GetRequiredService<ICommissionInvoiceRepository>();
        var ledgerRepo = sp.GetRequiredService<ICommissionLedgerRepository>();
        var subscriptionRepo = sp.GetRequiredService<ISubscriptionRepository>();
        var uow = sp.GetRequiredService<IEntitlementsUnitOfWork>();
        var publisher = sp.GetRequiredService<IPublisher>();
        var emailSender = sp.GetRequiredService<IEmailSender>();
        var contactResolver = sp.GetRequiredService<ITenantAdminEmailResolver>();
        var urlResolver = sp.GetRequiredService<ITenantUrlResolver>();

        var pendingInvoices = await invoiceRepo.GetPendingForRetryAsync(MaxAutoChargeAttempts, ct);

        _logger.LogInformation("Found {Count} pending commission invoices for retry", pendingInvoices.Count);

        foreach (var invoice in pendingInvoices)
        {
            try
            {
                var activeSub = await subscriptionRepo.GetActiveBaseAsync(invoice.TenantId, ct);
                if (activeSub is null || string.IsNullOrEmpty(activeSub.GatewayCustomerId))
                {
                    _logger.LogWarning(
                        "Cannot retry charge for {InvoiceNumber} — Tenant {TenantId} has no Stripe customer ID",
                        invoice.InvoiceNumber, invoice.TenantId);
                    continue;
                }

                bool charged = false;

                try
                {
                    var piService = new PaymentIntentService();
                    var pi = await piService.CreateAsync(new PaymentIntentCreateOptions
                    {
                        Amount = (long)(invoice.TotalCommission * 100),
                        Currency = invoice.Currency.ToString().ToLower(),
                        Customer = activeSub.GatewayCustomerId,
                        Description = $"Platform Commission Retry — {invoice.InvoiceNumber}",
                        Metadata = new Dictionary<string, string>
                        {
                            ["commission_invoice_id"] = invoice.Id.ToString(),
                            ["invoice_number"] = invoice.InvoiceNumber,
                            ["tenant_id"] = invoice.TenantId.ToString(),
                            ["attempt"] = (invoice.AutoChargeAttempts + 1).ToString(),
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

                        // Mark all ledger entries paid
                        var entries = await ledgerRepo.GetByInvoiceAsync(invoice.Id, ct);
                        await ledgerRepo.MarkAsPaidAsync(entries.Select(e => e.Id), ct);

                        await uow.SaveChangesAsync(ct);
                        charged = true;

                        _logger.LogInformation(
                            "Commission retry succeeded for {InvoiceNumber} (Attempt {N})",
                            invoice.InvoiceNumber, invoice.AutoChargeAttempts);

                        // Send receipt email
                        await SendChargeResultEmailAsync("paid", invoice, contactResolver, emailSender, urlResolver, ct);
                    }
                }
                catch (StripeException ex)
                {
                    var declineCode = ex.StripeError?.DeclineCode ?? ex.StripeError?.Code ?? "unknown";
                    _logger.LogWarning(
                        "Commission retry failed for {InvoiceNumber} (Attempt {N}): {Code}",
                        invoice.InvoiceNumber, invoice.AutoChargeAttempts + 1, declineCode);

                    invoice.AutoChargeAttempts++;
                    invoice.LastChargeAttemptAt = DateTime.UtcNow;
                    invoice.LastChargeFailureReason = declineCode;
                    charged = false;
                }

                if (!charged)
                {
                    var nextAttempt = invoice.AutoChargeAttempts;
                    bool isExhausted = nextAttempt >= MaxAutoChargeAttempts && invoice.DueDate <= DateTime.UtcNow;

                    if (isExhausted)
                    {
                        // Enforcement: suspend tenant
                        invoice.Status = CommissionInvoiceStatus.Overdue;
                        invoiceRepo.Update(invoice);
                        await uow.SaveChangesAsync(ct);

                        await publisher.Publish(new Domain.Events.CommissionInvoiceOverdueEvent(
                            CommissionInvoiceId: invoice.Id,
                            TenantId: invoice.TenantId,
                            TotalCommission: invoice.TotalCommission,
                            Currency: invoice.Currency.ToString(),
                            InvoiceNumber: invoice.InvoiceNumber,
                            FailedAttempts: invoice.AutoChargeAttempts), ct);

                        _logger.LogWarning(
                            "Commission invoice {InvoiceNumber} marked Overdue — dispatching suspension event for Tenant {TenantId}",
                            invoice.InvoiceNumber, invoice.TenantId);

                        await SendChargeResultEmailAsync("overdue", invoice, contactResolver, emailSender, urlResolver, ct);
                    }
                    else
                    {
                        // Schedule next retry with exponential backoff
                        var retryDays = nextAttempt < RetryIntervalsDays.Length
                            ? RetryIntervalsDays[nextAttempt]
                            : RetryIntervalsDays[^1];

                        invoice.NextRetryAt = DateTime.UtcNow.AddDays(retryDays);
                        invoiceRepo.Update(invoice);
                        await uow.SaveChangesAsync(ct);

                        _logger.LogInformation(
                            "Commission retry scheduled for {InvoiceNumber} in {Days} days",
                            invoice.InvoiceNumber, retryDays);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unexpected error during commission retry for invoice {InvoiceId}", invoice.Id);
            }
        }
    }

    /// <summary>
    /// Check if any tenant has exceeded the unbilled commission threshold.
    /// Threshold is read from ConnectPlatformSettings.CommissionThresholdAmount.
    /// If threshold = 0, threshold-based invoicing is disabled.
    /// </summary>
    private async Task CheckCommissionThresholdsAsync(IServiceProvider sp, CancellationToken ct)
    {
        var settingsRepo = sp.GetRequiredService<IConnectPlatformSettingsRepository>();
        var ledgerRepo = sp.GetRequiredService<ICommissionLedgerRepository>();
        var subscriptionRepo = sp.GetRequiredService<ISubscriptionRepository>();

        var settings = await settingsRepo.GetAsync(ct);
        var threshold = settings?.CommissionInvoiceThresholdAmount ?? 0m;

        if (threshold <= 0)
        {
            _logger.LogDebug("Commission threshold invoicing disabled (threshold = {Threshold})", threshold);
            return;
        }

        // Find all tenants with Unbilled entries
        var allUnbilled = await ledgerRepo.GetAllUnbilledAsync(ct);
        var tenantGroups = allUnbilled
            .GroupBy(e => new { e.TenantId, e.Currency })
            .Where(g => g.Sum(e => e.CommissionAmount) >= threshold)
            .ToList();

        foreach (var group in tenantGroups)
        {
            _logger.LogInformation(
                "Tenant {TenantId} has exceeded commission threshold ({Total} {Currency} >= {Threshold}) — triggering early invoice",
                group.Key.TenantId, group.Sum(e => e.CommissionAmount), group.Key.Currency, threshold);

            await CommissionInvoicingJob.RunRollupAsync(
                sp, CommissionInvoiceTrigger.Threshold, ct, group.Key.TenantId);
        }
    }

    private static async Task SendChargeResultEmailAsync(
        string type, CommissionInvoice invoice,
        ITenantAdminEmailResolver contactResolver, IEmailSender emailSender,
        ITenantUrlResolver urlResolver, CancellationToken ct)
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
                    Page(
                        "Payment confirmed ✅",
                        $"Commission Invoice {invoice.InvoiceNumber}",
                        P($"Your commission invoice {Strong(invoice.InvoiceNumber)} of {Em($"{invoice.TotalCommission:F2} {invoice.Currency}")} has been paid. Thank you!")
                            + Button(billingUrl, "View Invoice Details →", EmailTone.Success),
                        logoUrl,
                        preheader: $"Commission invoice {invoice.InvoiceNumber} paid.")),
                "overdue" => (
                    $"🚨 Commission Invoice {invoice.InvoiceNumber} — Account Access Suspended",
                    Page(
                        "Account access suspended 🚨",
                        "An overdue commission invoice requires payment",
                        P($"Your commission invoice {Strong(invoice.InvoiceNumber)} of {Em($"{invoice.TotalCommission:F2} {invoice.Currency}")} is overdue.")
                            + Callout($"After <strong>{invoice.AutoChargeAttempts} failed charge attempts</strong>, your account access has been suspended. Paying the invoice restores access immediately.", EmailTone.Danger)
                            + Button(billingUrl, "Pay Now to Restore Access →", EmailTone.Danger)
                            + Muted("Need help? Reply to this email and our support team will assist you."),
                        logoUrl,
                        preheader: $"Invoice {invoice.InvoiceNumber} overdue — account suspended.")),
                _ => ("", "")
            };

            if (!string.IsNullOrEmpty(subject))
                await emailSender.ForRole(EmailSenderRole.Billing).SendEmailAsync(contact.Email, subject, body, ct);
        }
        catch { /* Non-critical — log already handled */ }
    }
}
