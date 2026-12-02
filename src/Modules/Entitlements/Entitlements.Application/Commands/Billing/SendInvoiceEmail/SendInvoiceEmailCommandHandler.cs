using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Localization;
using Entitlements.Application.Commands.Billing.SendInvoiceEmail;
using Entitlements.Application.Queries.Billing.GetInvoicePdf;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.Commands.Billing.SendInvoiceEmail;

/// <summary>
/// Executes the business operations for processing the <see cref="SendInvoiceEmail"/> command.
/// Integrates with ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class SendInvoiceEmailCommandHandler
    : IRequestHandler<SendInvoiceEmailCommand, Result>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ITenantAdminEmailResolver _contactResolver;
    private readonly IEmailSender _emailSender;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ISender _mediator;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ILogger<SendInvoiceEmailCommandHandler> _logger;
    private readonly IPermissionChecker _permissionChecker;

    public SendInvoiceEmailCommandHandler(
        IInvoiceRepository invoiceRepo,
        ITenantInfoResolver tenantInfoResolver,
        ITenantAdminEmailResolver contactResolver,
        IEmailSender emailSender,
        IIdEncryptionService idEncryption,
        ISender mediator,
        ITenantUrlResolver urlResolver,
        ILogger<SendInvoiceEmailCommandHandler> logger,
        IPermissionChecker permissionChecker
    )
    {
        _invoiceRepo = invoiceRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _contactResolver = contactResolver;
        _emailSender = emailSender;
        _idEncryption = idEncryption;
        _mediator = mediator;
        _urlResolver = urlResolver;
        _logger = logger;
        _permissionChecker = permissionChecker;
    }

    public async Task<Result> Handle(SendInvoiceEmailCommand request, CancellationToken ct)
    {
        var decryptedInvoiceId = _idEncryption.TryDecrypt(request.InvoiceId);
        if (decryptedInvoiceId is null || decryptedInvoiceId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid invoice ID.");
        var invoiceId = decryptedInvoiceId.Value;

        var invoice = await _invoiceRepo.GetByIdAsync(invoiceId, ct);
        if (invoice == null || invoice.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, "Invoice not found.");

        // Ownership gate. This command is the most sensitive of the three
        // invoice reads because it can deliver the document to an arbitrary
        // address via OverrideEmail — without this check, a caller could mail
        // another tenant's invoice to themselves.
        if (!await _permissionChecker.CanAccessTenantAsync(invoice.TenantId, ct))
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
                return Error.Validation(
                    "Invoice.NoAdminEmail",
                    "No protected admin email found for this tenant. Please provide an override email."
                );

            recipientEmail = contact.Email;
        }

        // ── Generate PDF ──
        var pdfResult = await _mediator.Send(new GetInvoicePdfQuery(request.InvoiceId), ct);

        if (!pdfResult.IsSuccess)
            return Result.Failure(
                Error.Validation("Invoice.PdfGenerationFailed", "Failed to generate invoice PDF.")
            );

        // ── Resolve tenant name ──
        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(invoice.TenantId, ct);
        var tenantName = tenantInfo?.Name ?? "Customer";

        // ── Send email ──
        var subject = $"Invoice {invoice.InvoiceNumber} — Payment Confirmation";
        var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));
        var body = BuildEmailBody(tenantName, invoice.InvoiceNumber, invoice.Total, logoUrl);
        var attachment = new EmailAttachment(
            $"invoice-{invoice.InvoiceNumber}.pdf",
            pdfResult.Value,
            "application/pdf"
        );

        try
        {
            await _emailSender
                .ForRole(EmailSenderRole.Billing)
                .SendEmailAsync(
                    recipient: recipientEmail,
                    subject: subject,
                    body: body,
                    cc: null,
                    bcc: null,
                    attachments: new[] { attachment },
                    cancellationToken: ct
                );
        }
        catch (EmailDeliveryException ex)
        {
            _logger.LogError(
                ex,
                "Failed to send invoice email for Invoice {InvoiceNumber} via {Provider} (Status: {StatusCode})",
                invoice.InvoiceNumber,
                ex.Provider,
                ex.StatusCode
            );
            return Result.Failure(
                Error.Problem(
                    "Email.DeliveryFailed",
                    "Invoice email could not be delivered right now. Please try again later."
                )
            );
        }

        _logger.LogInformation(
            "Invoice email sent for Invoice {InvoiceNumber}",
            invoice.InvoiceNumber
        );

        return Result.Success();
    }

    private static string BuildEmailBody(
        string tenantName,
        string invoiceNumber,
        decimal amount,
        string? logoUrl
    )
    {
        var content =
            P(
                $"Hi,<br/>Your payment for {Strong(tenantName)} has been processed successfully. Here are the details:"
            )
            + Card(
                Rows(
                    Row("Invoice Number", invoiceNumber),
                    Row("Amount Paid", $"${amount:N2}", highlight: true),
                    Row("Status", Badge("✓ Paid", EmailTone.Success))
                ),
                "Payment Summary"
            )
            + Callout(
                "📎 A PDF copy of your invoice is attached to this email for your records.",
                EmailTone.Success
            )
            + Muted("Questions about billing? Reply to this email and we'll sort it out.");

        return Page(
            "Payment confirmed ✅",
            "Thank you for your payment",
            content,
            logoUrl,
            footerNote: "This is an automated payment notification from SCRIPE.",
            preheader: $"Invoice {invoiceNumber} — payment received."
        );
    }
}
