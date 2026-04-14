using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Queries;
using Entitlements.Domain.Interfaces;
using Identity.Domain.Interfaces;
using MediatR;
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
    private readonly ITenantRepository _tenantRepo;
    private readonly IAdminRepository _adminRepo;
    private readonly IEmailSender _emailSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ISender _mediator;
    private readonly ILogger<SendInvoiceEmailCommandHandler> _logger;

    public SendInvoiceEmailCommandHandler(
        IInvoiceRepository invoiceRepo,
        ITenantRepository tenantRepo,
        IAdminRepository adminRepo,
        IEmailSender emailSender,
        IIdEncryptionService idEncryption,
        ISender mediator,
        ILogger<SendInvoiceEmailCommandHandler> logger)
    {
        _invoiceRepo = invoiceRepo;
        _tenantRepo = tenantRepo;
        _adminRepo = adminRepo;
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
            var admins = await _adminRepo.GetPagedAsync(
                page: 1, pageSize: 1,
                accessibleTenantIds: new[] { invoice.TenantId },
                ct: ct);

            var adminEmail = admins.Items.FirstOrDefault()?.Email;
            if (string.IsNullOrWhiteSpace(adminEmail))
                return Error.Validation("Invoice.NoAdminEmail",
                    "No admin email found for this tenant. Please provide an override email.");

            recipientEmail = adminEmail;
        }

        // ── Generate PDF ──
        var pdfResult = await _mediator.Send(
            new GetInvoicePdfQuery(request.InvoiceId), ct);

        if (!pdfResult.IsSuccess)
            return Result.Failure(Error.Validation("Invoice.PdfGenerationFailed",
                "Failed to generate invoice PDF."));

        // ── Resolve tenant name ──
        var tenant = await _tenantRepo.GetByIdAsync(invoice.TenantId, ct);
        var tenantName = tenant?.Name ?? "Customer";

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
