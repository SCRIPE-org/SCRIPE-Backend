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

            // ── 2. Find tenant admin email ──
            var admins = await _adminRepo.GetPagedAsync(
                page: 1, pageSize: 1,
                accessibleTenantIds: new[] { @event.TenantId },
                ct: ct);

            var adminEmail = admins.Items.FirstOrDefault()?.Email;
            if (string.IsNullOrWhiteSpace(adminEmail))
            {
                _logger.LogWarning(
                    "No admin email found for Tenant {TenantId}, skipping invoice email",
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
            <body style="font-family: 'Segoe UI', Arial, sans-serif; color: #333; max-width: 600px; margin: 0 auto;">
                <div style="background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); padding: 30px; border-radius: 12px 12px 0 0; text-align: center;">
                    <h1 style="color: white; margin: 0; font-size: 24px;">Payment Confirmation</h1>
                </div>
                <div style="padding: 30px; background: #f8f9fa; border-radius: 0 0 12px 12px;">
                    <p>Dear <strong>{tenantName}</strong>,</p>
                    <p>Thank you for your payment. Your invoice has been successfully processed.</p>
                    <div style="background: white; border-radius: 8px; padding: 20px; margin: 20px 0; border-left: 4px solid #667eea;">
                        <table style="width: 100%; border-collapse: collapse;">
                            <tr>
                                <td style="padding: 8px 0; color: #666;">Invoice Number:</td>
                                <td style="padding: 8px 0; font-weight: bold; text-align: right;">{invoiceNumber}</td>
                            </tr>
                            <tr>
                                <td style="padding: 8px 0; color: #666;">Amount Paid:</td>
                                <td style="padding: 8px 0; font-weight: bold; text-align: right; color: #28a745;">${amount:N2}</td>
                            </tr>
                            <tr>
                                <td style="padding: 8px 0; color: #666;">Status:</td>
                                <td style="padding: 8px 0; text-align: right;"><span style="background: #d4edda; color: #155724; padding: 4px 12px; border-radius: 12px; font-size: 13px;">Paid</span></td>
                            </tr>
                        </table>
                    </div>
                    <p style="color: #666; font-size: 14px;">A PDF copy of your invoice is attached to this email for your records.</p>
                    <hr style="border: none; border-top: 1px solid #dee2e6; margin: 20px 0;" />
                    <p style="color: #999; font-size: 12px; text-align: center;">
                        This is an automated message. Please do not reply to this email.
                    </p>
                </div>
            </body>
            </html>
            """;
    }
}
