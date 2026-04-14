using Core.Application.Abstractions;
using Core.Application.Events;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Identity.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.EventHandlers;

/// <summary>
/// Handles InvoicePaidEvent: generates PDF and sends email to tenant admin.
/// This is a side-effect handler — failures are logged but never crash the payment flow.
/// </summary>
public sealed class InvoicePaidEventHandler
    : IDomainEventHandler<InvoicePaidEvent>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly ITenantRepository _tenantRepo;
    private readonly IAdminRepository _adminRepo;
    private readonly IEmailSender _emailSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ISender _mediator;
    private readonly ILogger<InvoicePaidEventHandler> _logger;

    public InvoicePaidEventHandler(
        IInvoiceRepository invoiceRepo,
        ITenantRepository tenantRepo,
        IAdminRepository adminRepo,
        IEmailSender emailSender,
        IIdEncryptionService idEncryption,
        ISender mediator,
        ILogger<InvoicePaidEventHandler> logger)
    {
        _invoiceRepo = invoiceRepo;
        _tenantRepo = tenantRepo;
        _adminRepo = adminRepo;
        _emailSender = emailSender;
        _idEncryption = idEncryption;
        _mediator = mediator;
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

            // ── 2. Find tenant's protected admin email (IsProtected = true) ──
            var protectedAdmin = await _adminRepo.GetProtectedAdminAsync(@event.TenantId, ct);
            var adminEmail = protectedAdmin?.Email;
            if (string.IsNullOrWhiteSpace(adminEmail))
            {
                _logger.LogWarning(
                    "No protected admin email found for Tenant {TenantId}, skipping invoice email",
                    @event.TenantId);
                return;
            }

            // ── 3. Generate PDF via existing query ──
            var encryptedId = _idEncryption.Encrypt(@event.InvoiceId);
            var pdfResult = await _mediator.Send(
                new Queries.GetInvoicePdfQuery(encryptedId), ct);

            if (!pdfResult.IsSuccess)
            {
                _logger.LogWarning(
                    "Failed to generate PDF for Invoice {InvoiceId}: {Error}",
                    @event.InvoiceId, pdfResult.Error.Message);
                return;
            }

            // ── 4. Send email with PDF attachment ──
            var subject = $"Invoice {@event.InvoiceNumber} — Payment Received";
            var body = BuildEmailBody(tenant.Name, @event.InvoiceNumber, @event.Amount);
            var attachment = new EmailAttachment(
                $"invoice-{@event.InvoiceNumber}.pdf",
                pdfResult.Value,
                "application/pdf");

            await _emailSender.SendEmailAsync(
                to: adminEmail,
                subject: subject,
                body: body,
                cc: null,
                bcc: null,
                attachments: new[] { attachment },
                cancellationToken: ct);

            _logger.LogInformation(
                "Invoice email sent to {Email} for Invoice {InvoiceNumber} (Tenant: {TenantName})",
                adminEmail, @event.InvoiceNumber, tenant.Name);
        }
        catch (Exception ex)
        {
            // Side-effect: log and continue — never fail the payment flow
            _logger.LogError(ex,
                "Failed to send invoice email for Invoice {InvoiceId} (Tenant: {TenantId})",
                @event.InvoiceId, @event.TenantId);
        }
    }

    private static string BuildEmailBody(string tenantName, string invoiceNumber, decimal amount)
    {
        return $"""
            <html>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #f4f4f5; padding: 40px 0; margin: 0;">
              <div style="max-width: 560px; margin: 0 auto; background: #fff; border-radius: 12px; overflow: hidden; box-shadow: 0 2px 8px rgba(0,0,0,0.06);">
                <div style="background: linear-gradient(135deg, #10b981, #059669); padding: 32px 24px; text-align: center;">
                  <div style="display: inline-block; background: rgba(255,255,255,0.2); border-radius: 50%; padding: 12px; margin: 0 0 12px;">
                    <span style="color: #fff; font-size: 28px;">✓</span>
                  </div>
                  <h1 style="color: #fff; margin: 0; font-size: 22px; font-weight: 600;">Payment Confirmed</h1>
                  <p style="color: rgba(255,255,255,0.85); margin: 8px 0 0; font-size: 14px;">Thank you for your payment</p>
                </div>
                <div style="padding: 32px 24px;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 24px;">
                    Hi,<br/>Your payment for <strong>{tenantName}</strong> has been successfully processed. Here are the details:
                  </p>

                  <div style="background: #f9fafb; border: 1px solid #e5e7eb; border-radius: 10px; padding: 20px; margin: 0 0 24px;">
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 8px 0;">Invoice Number</td>
                        <td style="color: #111827; font-size: 14px; font-weight: 600; text-align: right; padding: 8px 0;">{invoiceNumber}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 8px 0;">Amount Paid</td>
                        <td style="color: #059669; font-size: 18px; font-weight: 700; text-align: right; padding: 8px 0;">${amount:N2}</td>
                      </tr>
                      <tr>
                        <td style="color: #6b7280; font-size: 13px; padding: 8px 0;">Status</td>
                        <td style="text-align: right; padding: 8px 0;">
                          <span style="background: #d1fae5; color: #065f46; padding: 4px 14px; border-radius: 12px; font-size: 12px; font-weight: 600;">Paid</span>
                        </td>
                      </tr>
                    </table>
                  </div>

                  <div style="background: #f0fdf4; border: 1px solid #bbf7d0; border-radius: 8px; padding: 14px; margin: 0 0 16px;">
                    <p style="color: #166534; font-size: 13px; margin: 0;">
                      📎 A PDF copy of your invoice is attached to this email for your records.
                    </p>
                  </div>
                </div>
                <div style="border-top: 1px solid #e5e7eb; padding: 16px 24px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">This is an automated payment notification from NEXORA. Please do not reply to this email.</p>
                </div>
              </div>
            </body>
            </html>
            """;
    }
}
