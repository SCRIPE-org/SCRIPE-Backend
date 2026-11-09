using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Events;
using Entitlements.Application.Queries.Billing.GetInvoicePdf;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.EventHandlers;

/// <summary>
/// Handles InvoicePaidEvent: generates branded PDF invoice and sends an enterprise-grade
/// welcome/payment confirmation email to the tenant admin.
///
/// For FIRST payments (checkout.session.completed):
///   → Welcome email with system access link, edition info, and PDF invoice.
/// For RENEWAL payments (invoice.paid):
///   → Renewal confirmation email with PDF invoice.
///
/// Emails use the SCRIPE brand design system (ScripeEmailTheme).
/// This is a side-effect handler — failures are logged but never crash the payment flow.
/// </summary>
public sealed class InvoicePaidEventHandler : IDomainEventHandler<InvoicePaidEvent>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly ITenantAdminEmailResolver _contactResolver;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IEmailSender _emailSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ISender _mediator;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ILogger<InvoicePaidEventHandler> _logger;

    public InvoicePaidEventHandler(
        IInvoiceRepository invoiceRepo,
        ITenantAdminEmailResolver contactResolver,
        ITenantInfoResolver tenantInfoResolver,
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IEmailSender emailSender,
        IIdEncryptionService idEncryption,
        ISender mediator,
        ITenantUrlResolver urlResolver,
        ILogger<InvoicePaidEventHandler> logger
    )
    {
        _invoiceRepo = invoiceRepo;
        _contactResolver = contactResolver;
        _tenantInfoResolver = tenantInfoResolver;
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _emailSender = emailSender;
        _idEncryption = idEncryption;
        _mediator = mediator;
        _urlResolver = urlResolver;
        _logger = logger;
    }

    public async Task Handle(
        DomainEventNotification<InvoicePaidEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;

        try
        {
            _logger.LogInformation(
                "Processing InvoicePaidEvent for Invoice {InvoiceId} (Tenant: {TenantId}, Amount: {Amount})",
                @event.InvoiceId,
                @event.TenantId,
                @event.Amount
            );

            // ── 1. Resolve tenant info ──
            var tenantInfo = await _tenantInfoResolver.GetByIdAsync(@event.TenantId, ct);
            if (tenantInfo == null)
            {
                _logger.LogWarning(
                    "Tenant {TenantId} not found for invoice email",
                    @event.TenantId
                );
                return;
            }

            // ── 2. Find tenant's protected admin contact ──
            var contact = await _contactResolver.ResolveAsync(@event.TenantId, ct);
            var adminEmail = contact?.Email;
            var adminName = contact?.DisplayName ?? "Admin";
            if (string.IsNullOrWhiteSpace(adminEmail))
            {
                _logger.LogWarning(
                    "No protected admin email found for Tenant {TenantId}, skipping invoice email",
                    @event.TenantId
                );
                return;
            }

            // ── 3. Resolve subscription + edition info ──
            var subscription = await _subscriptionRepo.GetActiveBaseAsync(@event.TenantId, ct);
            string editionName = "Your Plan";
            string subscriptionType = "";
            string? endDateStr = null;
            var isFirstPayment = false;

            if (subscription != null)
            {
                var edition = await _editionRepo.GetByIdAsync(subscription.EditionId, ct);
                editionName = edition?.DisplayNameEn ?? edition?.Name ?? "Your Plan";
                subscriptionType = subscription.Type.ToString();
                endDateStr = subscription.EndDate?.ToString("MMM dd, yyyy");

                // First payment = subscription was *just* activated (started within last 5 mins)
                isFirstPayment = subscription.StartDate >= DateTime.UtcNow.AddMinutes(-5);
            }

            // ── 4. Build login URL (subdomain-aware: production vs dev) ──
            // Production: https://acme.scripe.org/login
            // Dev:        http://localhost:3000/login?_tenant=ACME
            var loginUrl = await _urlResolver.GetLoginUrlAsync(
                @event.TenantId,
                tenantInfo.Code,
                ct
            );

            // ── 5. Generate PDF invoice via existing query ──
            byte[]? pdfBytes = null;
            try
            {
                var encryptedId = _idEncryption.Encrypt(@event.InvoiceId);
                var pdfResult = await _mediator.Send(new GetInvoicePdfQuery(encryptedId), ct);

                if (pdfResult.IsSuccess)
                    pdfBytes = pdfResult.Value;
                else
                    _logger.LogWarning(
                        "Failed to generate PDF for Invoice {InvoiceId}: {Error}",
                        @event.InvoiceId,
                        pdfResult.Error.Message
                    );
            }
            catch (Exception pdfEx)
            {
                _logger.LogWarning(
                    pdfEx,
                    "PDF generation failed for Invoice {InvoiceId}, sending email without attachment",
                    @event.InvoiceId
                );
            }

            // ── 6. Build and send enterprise email ──
            var subject = isFirstPayment
                ? $"🎉 Welcome to {editionName} — Your Subscription is Active!"
                : $"✅ Payment Confirmed — Invoice {@event.InvoiceNumber}";

            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));

            var body = isFirstPayment
                ? BuildWelcomeEmail(
                    adminName,
                    tenantInfo.Name,
                    editionName,
                    subscriptionType,
                    endDateStr,
                    @event.InvoiceNumber,
                    @event.Amount,
                    loginUrl,
                    tenantInfo.Code,
                    logoUrl
                )
                : BuildRenewalEmail(
                    adminName,
                    tenantInfo.Name,
                    editionName,
                    subscriptionType,
                    @event.InvoiceNumber,
                    @event.Amount,
                    logoUrl
                );

            var attachments =
                pdfBytes != null
                    ? new[]
                    {
                        new EmailAttachment(
                            $"SCRIPE-Invoice-{@event.InvoiceNumber}.pdf",
                            pdfBytes,
                            "application/pdf"
                        ),
                    }
                    : Array.Empty<EmailAttachment>();

            await _emailSender
                .ForRole(EmailSenderRole.Billing)
                .SendEmailAsync(
                    recipient: adminEmail,
                    subject: subject,
                    body: body,
                    cc: null,
                    bcc: null,
                    attachments: attachments,
                    cancellationToken: ct
                );

            _logger.LogInformation(
                "Invoice email sent for Invoice {InvoiceNumber} (TenantId: {TenantId}, FirstPayment: {IsFirst})",
                @event.InvoiceNumber,
                @event.TenantId,
                isFirstPayment
            );
        }
        catch (Exception ex)
        {
            // Side-effect: log and continue — never fail the payment flow
            _logger.LogError(
                ex,
                "Failed to send invoice email for Invoice {InvoiceId} (Tenant: {TenantId})",
                @event.InvoiceId,
                @event.TenantId
            );
        }
    }

    // ────────────────────────────────────────────────────────────────────────────
    //  WELCOME EMAIL — First-time payment (SCRIPE-branded via ScripeEmailTheme)
    // ────────────────────────────────────────────────────────────────────────────

    private static string BuildWelcomeEmail(
        string adminName,
        string tenantName,
        string editionName,
        string subscriptionType,
        string? endDate,
        string invoiceNumber,
        decimal amount,
        string loginUrl,
        string tenantCode,
        string? logoUrl
    )
    {
        var billingCycle = subscriptionType switch
        {
            "Lifetime" => "One-Time (Lifetime)",
            "Yearly" => "Annual",
            "Monthly" => "Monthly",
            _ => subscriptionType,
        };

        var detailRows = Rows(
            Row("Plan", editionName),
            Row("Billing Cycle", billingCycle),
            Row("Organization", tenantName),
            Row("Tenant Code", tenantCode) + (endDate != null ? Row("Next Renewal", endDate) : "")
        );

        var content =
            P($"Hi {Strong(adminName)},")
            + P(
                $"Congratulations! Your payment has been processed and your organization {Strong(tenantName)} is now fully activated on the {Em(editionName)} plan. We're thrilled to have you on board."
            )
            + Card(detailRows, "Subscription Details")
            + Card(
                Rows(
                    Row("Invoice", invoiceNumber),
                    Row("Amount Paid", $"${amount:N2}", highlight: true),
                    Row("Status", Badge("✓ Paid", EmailTone.Success))
                ),
                "Payment Summary"
            )
            + Button(loginUrl, "Access Your Dashboard →")
            + Steps(
                ("Sign in", "click the button above or visit your login page"),
                ("Invite your team", "add admins and configure roles from Settings"),
                ("Make it yours", "customize branding, modules and permissions")
            )
            + Callout(
                "📎 Your full invoice (PDF) is attached to this email for your records.",
                EmailTone.Info
            )
            + Muted("Need help getting set up? Reply to this email — our team responds fast.");

        return Page(
            "Welcome to SCRIPE! 🎉",
            $"Your {editionName} subscription is now active",
            content,
            logoUrl,
            preheader: $"Your {editionName} subscription is active — let's get you set up."
        );
    }

    // ────────────────────────────────────────────────────────────────────────────
    //  RENEWAL EMAIL — Recurring payment confirmation
    // ────────────────────────────────────────────────────────────────────────────

    private static string BuildRenewalEmail(
        string adminName,
        string tenantName,
        string editionName,
        string subscriptionType,
        string invoiceNumber,
        decimal amount,
        string? logoUrl
    )
    {
        var billingCycle = subscriptionType switch
        {
            "Lifetime" => "One-Time",
            "Yearly" => "Annual",
            "Monthly" => "Monthly",
            _ => subscriptionType,
        };

        var content =
            P($"Hi {Strong(adminName)},")
            + P(
                $"Your {billingCycle.ToLowerInvariant()} payment for {Strong(tenantName)} ({Em(editionName)}) was processed successfully. Everything keeps running without interruption."
            )
            + Card(
                Rows(
                    Row("Invoice Number", invoiceNumber),
                    Row("Plan", $"{editionName} ({billingCycle})"),
                    Row("Amount Paid", $"${amount:N2}", highlight: true),
                    Row("Status", Badge("✓ Paid", EmailTone.Success))
                ),
                "Payment Summary"
            )
            + Callout(
                "📎 A PDF copy of your invoice is attached to this email for your records.",
                EmailTone.Success
            )
            + Muted("Questions about this charge? Reply to this email and we'll sort it out.");

        return Page(
            "Payment confirmed ✅",
            "Your subscription has been renewed successfully",
            content,
            logoUrl,
            preheader: $"Invoice {invoiceNumber} paid — your {editionName} plan is renewed."
        );
    }
}
