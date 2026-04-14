using Core.Application.Abstractions;
using Core.Application.Events;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Identity.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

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
/// This is a side-effect handler — failures are logged but never crash the payment flow.
/// </summary>
public sealed class InvoicePaidEventHandler
    : IDomainEventHandler<InvoicePaidEvent>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly ITenantRepository _tenantRepo;
    private readonly IAdminRepository _adminRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IEmailSender _emailSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ISender _mediator;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ILogger<InvoicePaidEventHandler> _logger;

    public InvoicePaidEventHandler(
        IInvoiceRepository invoiceRepo,
        ITenantRepository tenantRepo,
        IAdminRepository adminRepo,
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IEmailSender emailSender,
        IIdEncryptionService idEncryption,
        ISender mediator,
        ITenantUrlResolver urlResolver,
        ILogger<InvoicePaidEventHandler> logger)
    {
        _invoiceRepo = invoiceRepo;
        _tenantRepo = tenantRepo;
        _adminRepo = adminRepo;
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
        CancellationToken ct)
    {
        var @event = notification.Event;

        try
        {
            _logger.LogInformation(
                "Processing InvoicePaidEvent for Invoice {InvoiceId} (Tenant: {TenantId}, Amount: {Amount})",
                @event.InvoiceId, @event.TenantId, @event.Amount);

            // ── 1. Resolve tenant ──
            var tenant = await _tenantRepo.GetByIdAsync(@event.TenantId, ct);
            if (tenant == null)
            {
                _logger.LogWarning("Tenant {TenantId} not found for invoice email", @event.TenantId);
                return;
            }

            // ── 2. Find tenant's protected admin email ──
            var protectedAdmin = await _adminRepo.GetProtectedAdminAsync(@event.TenantId, ct);
            var adminEmail = protectedAdmin?.Email;
            var adminName = !string.IsNullOrWhiteSpace(protectedAdmin?.FirstName)
                ? $"{protectedAdmin.FirstName} {protectedAdmin.LastName}".Trim()
                : protectedAdmin?.Username ?? "Admin";
            if (string.IsNullOrWhiteSpace(adminEmail))
            {
                _logger.LogWarning(
                    "No protected admin email found for Tenant {TenantId}, skipping invoice email",
                    @event.TenantId);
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
            // Production: https://acme.nexora.com/login
            // Dev:        http://localhost:3000/login?_tenant=ACME
            var loginUrl = await _urlResolver.GetLoginUrlAsync(@event.TenantId, tenant.Code, ct);

            // ── 5. Generate PDF invoice via existing query ──
            byte[]? pdfBytes = null;
            try
            {
                var encryptedId = _idEncryption.Encrypt(@event.InvoiceId);
                var pdfResult = await _mediator.Send(
                    new Queries.GetInvoicePdfQuery(encryptedId), ct);

                if (pdfResult.IsSuccess)
                    pdfBytes = pdfResult.Value;
                else
                    _logger.LogWarning(
                        "Failed to generate PDF for Invoice {InvoiceId}: {Error}",
                        @event.InvoiceId, pdfResult.Error.Message);
            }
            catch (Exception pdfEx)
            {
                _logger.LogWarning(pdfEx,
                    "PDF generation failed for Invoice {InvoiceId}, sending email without attachment",
                    @event.InvoiceId);
            }

            // ── 6. Build and send enterprise email ──
            var subject = isFirstPayment
                ? $"🎉 Welcome to {editionName} — Your Subscription is Active!"
                : $"✅ Payment Confirmed — Invoice {@event.InvoiceNumber}";

            var body = isFirstPayment
                ? BuildWelcomeEmail(adminName, tenant.Name, editionName, subscriptionType,
                    endDateStr, @event.InvoiceNumber, @event.Amount, loginUrl, tenant.Code)
                : BuildRenewalEmail(adminName, tenant.Name, editionName, subscriptionType,
                    @event.InvoiceNumber, @event.Amount);

            var attachments = pdfBytes != null
                ? new[]
                {
                    new EmailAttachment(
                        $"NEXORA-Invoice-{@event.InvoiceNumber}.pdf",
                        pdfBytes,
                        "application/pdf")
                }
                : Array.Empty<EmailAttachment>();

            await _emailSender.SendEmailAsync(
                to: adminEmail,
                subject: subject,
                body: body,
                cc: null,
                bcc: null,
                attachments: attachments,
                cancellationToken: ct);

            _logger.LogInformation(
                "Invoice email sent to {Email} for Invoice {InvoiceNumber} (Tenant: {TenantName}, FirstPayment: {IsFirst})",
                adminEmail, @event.InvoiceNumber, tenant.Name, isFirstPayment);
        }
        catch (Exception ex)
        {
            // Side-effect: log and continue — never fail the payment flow
            _logger.LogError(ex,
                "Failed to send invoice email for Invoice {InvoiceId} (Tenant: {TenantId})",
                @event.InvoiceId, @event.TenantId);
        }
    }

    // ────────────────────────────────────────────────────────────────────────────
    //  WELCOME EMAIL — First-time payment (enterprise-grade)
    // ────────────────────────────────────────────────────────────────────────────

    private static string BuildWelcomeEmail(
        string adminName, string tenantName, string editionName, string subscriptionType,
        string? endDate, string invoiceNumber, decimal amount, string loginUrl, string tenantCode)
    {
        var billingCycle = subscriptionType switch
        {
            "Lifetime" => "One-Time (Lifetime)",
            "Yearly" => "Annual",
            "Monthly" => "Monthly",
            _ => subscriptionType
        };

        var renewalRow = endDate != null
            ? $"""
                <tr>
                  <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Next Renewal</td>
                  <td style="color: #111827; font-size: 14px; font-weight: 500; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">{endDate}</td>
                </tr>
              """
            : "";

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif; background: #0f172a; padding: 0; margin: 0; -webkit-font-smoothing: antialiased;">
              <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">

                <!-- Header Banner -->
                <div style="background: linear-gradient(135deg, #6366f1 0%, #8b5cf6 35%, #a855f7 70%, #c084fc 100%); border-radius: 16px 16px 0 0; padding: 48px 32px; text-align: center;">
                  <div style="display: inline-block; background: rgba(255,255,255,0.18); backdrop-filter: blur(8px); border-radius: 50%; width: 72px; height: 72px; line-height: 72px; margin: 0 0 20px; font-size: 32px;">
                    🎉
                  </div>
                  <h1 style="color: #ffffff; font-size: 26px; font-weight: 700; margin: 0 0 8px; letter-spacing: -0.5px;">Welcome to NEXORA!</h1>
                  <p style="color: rgba(255,255,255,0.85); font-size: 15px; margin: 0; font-weight: 400;">Your {{editionName}} subscription is now active</p>
                </div>

                <!-- Main Body -->
                <div style="background: #ffffff; padding: 40px 32px; border-left: 1px solid #e5e7eb; border-right: 1px solid #e5e7eb;">
                  <p style="color: #374151; font-size: 16px; line-height: 1.7; margin: 0 0 28px;">
                    Hi <strong>{{adminName}}</strong>,<br/><br/>
                    Congratulations! Your payment has been successfully processed and your organization
                    <strong>{{tenantName}}</strong> is now fully activated on the <strong style="color: #7c3aed;">{{editionName}}</strong> plan.
                  </p>

                  <!-- Subscription Details Card -->
                  <div style="background: linear-gradient(135deg, #faf5ff 0%, #f5f3ff 100%); border: 1px solid #e9d5ff; border-radius: 12px; padding: 24px; margin: 0 0 28px;">
                    <h3 style="color: #6d28d9; font-size: 13px; font-weight: 600; text-transform: uppercase; letter-spacing: 1px; margin: 0 0 16px;">Subscription Details</h3>
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #e9d5ff;">Plan</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 600; text-align: right; padding: 10px 0; border-bottom: 1px solid #e9d5ff;">{{editionName}}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Billing Cycle</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 500; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">{{billingCycle}}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Organization</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 500; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">{{tenantName}}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Tenant Code</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 500; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;"><code style="background: #f3f4f6; padding: 2px 8px; border-radius: 4px; font-family: monospace;">{{tenantCode}}</code></td>
                      </tr>
                      {{renewalRow}}
                    </table>
                  </div>

                  <!-- Invoice Summary -->
                  <div style="background: #f0fdf4; border: 1px solid #bbf7d0; border-radius: 12px; padding: 20px 24px; margin: 0 0 28px;">
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="color: #166534; font-size: 14px; font-weight: 500;">Invoice {{invoiceNumber}}</td>
                        <td style="color: #166534; font-size: 22px; font-weight: 700; text-align: right;">${{amount:N2}}</td>
                      </tr>
                      <tr>
                        <td colspan="2" style="padding: 8px 0 0;">
                          <span style="background: #dcfce7; color: #166534; padding: 4px 12px; border-radius: 20px; font-size: 11px; font-weight: 600; text-transform: uppercase; letter-spacing: 0.5px;">✓ Paid</span>
                        </td>
                      </tr>
                    </table>
                  </div>

                  <!-- CTA Button -->
                  <div style="text-align: center; margin: 0 0 28px;">
                    <a href="{{loginUrl}}" style="display: inline-block; background: linear-gradient(135deg, #6366f1, #8b5cf6); color: #ffffff; text-decoration: none; padding: 16px 40px; border-radius: 10px; font-size: 15px; font-weight: 600; letter-spacing: 0.3px; box-shadow: 0 4px 14px rgba(99, 102, 241, 0.4);">
                      Access Your Dashboard →
                    </a>
                  </div>

                  <!-- Quick Start Steps -->
                  <div style="background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 12px; padding: 24px; margin: 0 0 16px;">
                    <h3 style="color: #334155; font-size: 14px; font-weight: 600; margin: 0 0 16px;">🚀 Quick Start Guide</h3>
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="padding: 8px 12px 8px 0; vertical-align: top; width: 32px;">
                          <span style="display: inline-block; background: #6366f1; color: #fff; width: 24px; height: 24px; border-radius: 50%; text-align: center; line-height: 24px; font-size: 12px; font-weight: 700;">1</span>
                        </td>
                        <td style="color: #475569; font-size: 14px; padding: 8px 0; line-height: 1.5;">
                          <strong style="color: #1e293b;">Sign in</strong> — Click the button above or visit your login page
                        </td>
                      </tr>
                      <tr>
                        <td style="padding: 8px 12px 8px 0; vertical-align: top;">
                          <span style="display: inline-block; background: #6366f1; color: #fff; width: 24px; height: 24px; border-radius: 50%; text-align: center; line-height: 24px; font-size: 12px; font-weight: 700;">2</span>
                        </td>
                        <td style="color: #475569; font-size: 14px; padding: 8px 0; line-height: 1.5;">
                          <strong style="color: #1e293b;">Invite your team</strong> — Add admins & configure roles from Settings
                        </td>
                      </tr>
                      <tr>
                        <td style="padding: 8px 12px 8px 0; vertical-align: top;">
                          <span style="display: inline-block; background: #6366f1; color: #fff; width: 24px; height: 24px; border-radius: 50%; text-align: center; line-height: 24px; font-size: 12px; font-weight: 700;">3</span>
                        </td>
                        <td style="color: #475569; font-size: 14px; padding: 8px 0; line-height: 1.5;">
                          <strong style="color: #1e293b;">Configure your workspace</strong> — Customize branding, modules & permissions
                        </td>
                      </tr>
                    </table>
                  </div>

                  <!-- PDF Notice -->
                  <div style="background: #eff6ff; border: 1px solid #bfdbfe; border-radius: 8px; padding: 14px 18px; text-align: center;">
                    <p style="color: #1e40af; font-size: 13px; margin: 0;">
                      📎 Your full invoice (PDF) is attached to this email for your records.
                    </p>
                  </div>
                </div>

                <!-- Footer -->
                <div style="background: #f8fafc; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px; padding: 24px 32px; text-align: center;">
                  <p style="color: #6b7280; font-size: 12px; margin: 0 0 8px; line-height: 1.6;">
                    Need help? Reply to this email or contact our support team.
                  </p>
                  <p style="color: #9ca3af; font-size: 11px; margin: 0;">
                    © {{DateTime.UtcNow.Year}} NEXORA. All rights reserved. This is an automated payment confirmation.
                  </p>
                </div>

              </div>
            </body>
            </html>
            """;
    }

    // ────────────────────────────────────────────────────────────────────────────
    //  RENEWAL EMAIL — Recurring payment confirmation
    // ────────────────────────────────────────────────────────────────────────────

    private static string BuildRenewalEmail(
        string adminName, string tenantName, string editionName, string subscriptionType,
        string invoiceNumber, decimal amount)
    {
        var billingCycle = subscriptionType switch
        {
            "Lifetime" => "One-Time",
            "Yearly" => "Annual",
            "Monthly" => "Monthly",
            _ => subscriptionType
        };

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif; background: #f4f4f5; padding: 0; margin: 0; -webkit-font-smoothing: antialiased;">
              <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">

                <!-- Header -->
                <div style="background: linear-gradient(135deg, #10b981, #059669); border-radius: 16px 16px 0 0; padding: 40px 32px; text-align: center;">
                  <div style="display: inline-block; background: rgba(255,255,255,0.18); border-radius: 50%; width: 64px; height: 64px; line-height: 64px; margin: 0 0 16px; font-size: 28px;">
                    ✅
                  </div>
                  <h1 style="color: #ffffff; font-size: 24px; font-weight: 700; margin: 0 0 6px; letter-spacing: -0.3px;">Payment Confirmed</h1>
                  <p style="color: rgba(255,255,255,0.85); font-size: 14px; margin: 0;">Your subscription has been renewed successfully</p>
                </div>

                <!-- Body -->
                <div style="background: #ffffff; padding: 36px 32px; border-left: 1px solid #e5e7eb; border-right: 1px solid #e5e7eb;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 24px;">
                    Hi <strong>{{adminName}}</strong>,<br/><br/>
                    Your {{billingCycle}} payment for <strong>{{tenantName}}</strong> (<strong style="color: #059669;">{{editionName}}</strong>) has been processed successfully.
                  </p>

                  <!-- Invoice Summary -->
                  <div style="background: #f9fafb; border: 1px solid #e5e7eb; border-radius: 12px; padding: 24px; margin: 0 0 24px;">
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Invoice Number</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 600; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">{{invoiceNumber}}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Plan</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 500; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">{{editionName}} ({{billingCycle}})</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">Amount Paid</td>
                        <td style="color: #059669; font-size: 20px; font-weight: 700; text-align: right; padding: 10px 0; border-bottom: 1px solid #f3f4f6;">${{amount:N2}}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 10px 0;">Status</td>
                        <td style="text-align: right; padding: 10px 0;">
                          <span style="background: #dcfce7; color: #166534; padding: 4px 14px; border-radius: 20px; font-size: 11px; font-weight: 600; text-transform: uppercase; letter-spacing: 0.5px;">✓ Paid</span>
                        </td>
                      </tr>
                    </table>
                  </div>

                  <!-- PDF Notice -->
                  <div style="background: #f0fdf4; border: 1px solid #bbf7d0; border-radius: 8px; padding: 14px 18px; text-align: center;">
                    <p style="color: #166534; font-size: 13px; margin: 0;">
                      📎 A PDF copy of your invoice is attached to this email for your records.
                    </p>
                  </div>
                </div>

                <!-- Footer -->
                <div style="background: #f8fafc; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px; padding: 20px 32px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">
                    © {{DateTime.UtcNow.Year}} NEXORA. All rights reserved. This is an automated payment confirmation.
                  </p>
                </div>

              </div>
            </body>
            </html>
            """;
    }
}
