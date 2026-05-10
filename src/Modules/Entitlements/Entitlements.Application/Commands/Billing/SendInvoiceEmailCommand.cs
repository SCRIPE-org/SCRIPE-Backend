using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.Queries;
using Entitlements.Domain.Interfaces;

using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Manually sends (or re-sends) an invoice email with PDF attachment.
/// Used from the admin UI "Send Email" action.
/// </summary>
public sealed record SendInvoiceEmailCommand(
    string InvoiceId,
    string? OverrideEmail = null
) : ICommand;

public sealed class SendInvoiceEmailCommandHandler : ICommandHandler<SendInvoiceEmailCommand>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ITenantAdminEmailResolver _contactResolver;
    private readonly IEmailSender _emailSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ISender _mediator;
    private readonly ILogger<SendInvoiceEmailCommandHandler> _logger;

    public SendInvoiceEmailCommandHandler(
        IInvoiceRepository invoiceRepo,
        ITenantInfoResolver tenantInfoResolver,
        ITenantAdminEmailResolver contactResolver,
        IEmailSender emailSender,
        IIdEncryptionService idEncryption,
        ISender mediator,
        ILogger<SendInvoiceEmailCommandHandler> logger)
    {
        _invoiceRepo = invoiceRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _contactResolver = contactResolver;
        _emailSender = emailSender;
        _idEncryption = idEncryption;
        _mediator = mediator;
        _logger = logger;
    }

    public async Task<Result> Handle(SendInvoiceEmailCommand request, CancellationToken ct)
    {
        var invoiceId = _idEncryption.Decrypt(request.InvoiceId);
        if (invoiceId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid invoice ID.");

        var invoice = await _invoiceRepo.GetByIdAsync(invoiceId, ct);
        if (invoice == null || invoice.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, "Invoice not found.");

        // ── Resolve recipient email ──
        string recipientEmail;
        if (!string.IsNullOrWhiteSpace(request.OverrideEmail))
        {
            recipientEmail = request.OverrideEmail;
        }
        else
        {
            var contact = await _contactResolver.ResolveAsync(invoice.TenantId, ct);
            if (contact == null || string.IsNullOrWhiteSpace(contact.Email))
                return Error.Validation("Invoice.NoAdminEmail",
                    "No protected admin email found for this tenant. Please provide an override email.");

            recipientEmail = contact.Email;
        }

        // ── Generate PDF ──
        var pdfResult = await _mediator.Send(
            new GetInvoicePdfQuery(request.InvoiceId), ct);

        if (!pdfResult.IsSuccess)
            return Result.Failure(Error.Validation("Invoice.PdfGenerationFailed",
                "Failed to generate invoice PDF."));

        // ── Resolve tenant name ──
        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(invoice.TenantId, ct);
        var tenantName = tenantInfo?.Name ?? "Customer";

        // ── Send email ──
        var subject = $"Invoice {invoice.InvoiceNumber} — Payment Confirmation";
        var body = BuildEmailBody(tenantName, invoice.InvoiceNumber, invoice.Total);
        var attachment = new EmailAttachment(
            $"invoice-{invoice.InvoiceNumber}.pdf",
            pdfResult.Value,
            "application/pdf");

        await _emailSender.SendEmailAsync(
            to: recipientEmail,
            subject: subject,
            body: body,
            cc: null,
            bcc: null,
            attachments: new[] { attachment },
            cancellationToken: ct);

        _logger.LogInformation(
            "Invoice email sent to {Email} for Invoice {InvoiceNumber}",
            recipientEmail, invoice.InvoiceNumber);

        return Result.Success();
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
