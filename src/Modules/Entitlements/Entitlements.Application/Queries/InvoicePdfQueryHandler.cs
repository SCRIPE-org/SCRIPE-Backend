using System.Net;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

/// <summary>
/// Handler for GetInvoicePdfQuery — generates a simple HTML-to-PDF invoice.
///
/// Uses a server-side HTML template rendered to PDF bytes.
/// If a real PDF library (QuestPDF, iTextSharp, etc.) is added later,
/// this handler is the single place to swap the implementation.
///
/// SECURITY: All user-controlled fields (InvoiceNumber, Description, Notes, Currency)
/// are HTML-encoded via WebUtility.HtmlEncode() to prevent HTML/XSS injection (OWASP A03).
/// </summary>
public sealed class GetInvoicePdfQueryHandler : IQueryHandler<GetInvoicePdfQuery, byte[]>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetInvoicePdfQueryHandler(
        IInvoiceRepository invoiceRepo,
        IIdEncryptionService idEncryption)
    {
        _invoiceRepo = invoiceRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<byte[]>> Handle(GetInvoicePdfQuery request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.InvoiceId);
        if (id == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid invoice ID.");

        var invoice = await _invoiceRepo.GetByIdAsync(id, ct);
        if (invoice == null || invoice.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, "Invoice not found.");

        // ── Build HTML invoice (all user fields HTML-encoded for security) ──
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'/>");
        sb.AppendLine("<style>");
        sb.AppendLine("body{font-family:'Segoe UI',Arial,sans-serif;margin:40px;color:#1a1a2e;}");
        sb.AppendLine("h1{color:#0f3460;border-bottom:3px solid #e94560;padding-bottom:10px;}");
        sb.AppendLine("table{width:100%;border-collapse:collapse;margin-top:20px;}");
        sb.AppendLine("th{background:#0f3460;color:white;padding:12px;text-align:left;}");
        sb.AppendLine("td{padding:10px;border-bottom:1px solid #eee;}");
        sb.AppendLine("tr:nth-child(even){background:#f8f9fa;}");
        sb.AppendLine(".total-row{font-weight:bold;font-size:1.1em;background:#e8f4f8!important;}");
        sb.AppendLine(".header-info{display:flex;justify-content:space-between;margin-bottom:20px;}");
        sb.AppendLine(".meta{color:#666;font-size:0.9em;}");
        sb.AppendLine(".amount{text-align:right;}");
        sb.AppendLine(".badge{display:inline-block;padding:4px 12px;border-radius:12px;font-size:0.85em;font-weight:600;}");
        sb.AppendLine(".badge-paid{background:#d4edda;color:#155724;}");
        sb.AppendLine(".badge-pending{background:#fff3cd;color:#856404;}");
        sb.AppendLine(".badge-overdue{background:#f8d7da;color:#721c24;}");
        sb.AppendLine("</style></head><body>");

        // Header — ENCODE invoice number (user-visible, could be custom)
        var safeInvoiceNumber = WebUtility.HtmlEncode(invoice.InvoiceNumber);
        sb.AppendLine($"<h1>Invoice #{safeInvoiceNumber}</h1>");
        sb.AppendLine("<div class='header-info'>");
        sb.AppendLine($"<div><p class='meta'>Date: {invoice.CreatedAt:yyyy-MM-dd}</p>");
        sb.AppendLine($"<p class='meta'>Due: {invoice.DueDate:yyyy-MM-dd}</p>");
        if (invoice.PaidAt.HasValue)
            sb.AppendLine($"<p class='meta'>Paid: {invoice.PaidAt.Value:yyyy-MM-dd}</p>");
        sb.AppendLine("</div>");

        var statusText = invoice.Status.ToString();
        var badgeClass = statusText switch
        {
            "Paid" => "badge-paid",
            "Overdue" => "badge-overdue",
            _ => "badge-pending"
        };
        sb.AppendLine($"<div><span class='badge {badgeClass}'>{WebUtility.HtmlEncode(statusText)}</span></div>");
        sb.AppendLine("</div>");

        // Billing cycle — ENCODE currency (user-selectable)
        var safeCurrency = WebUtility.HtmlEncode(invoice.Currency.ToString());
        var safeBillingCycle = WebUtility.HtmlEncode(invoice.BillingCycle.ToString());
        sb.AppendLine($"<p class='meta'>Billing Cycle: {safeBillingCycle} &middot; Currency: {safeCurrency}</p>");

        // Line items table
        sb.AppendLine("<table>");
        sb.AppendLine("<thead><tr><th>Description</th><th class='amount'>Qty</th><th class='amount'>Unit Price</th><th class='amount'>Total</th></tr></thead>");
        sb.AppendLine("<tbody>");

        if (invoice.LineItems is { Count: > 0 })
        {
            foreach (var item in invoice.LineItems)
            {
                // ENCODE description — this is the most critical field (user-writable)
                var safeDesc = WebUtility.HtmlEncode(item.Description);
                sb.AppendLine($"<tr><td>{safeDesc}</td><td class='amount'>{item.Quantity}</td><td class='amount'>{item.UnitPrice:N2}</td><td class='amount'>{item.Total:N2}</td></tr>");
            }
        }
        else
        {
            sb.AppendLine($"<tr><td>Subscription</td><td class='amount'>1</td><td class='amount'>{invoice.Total:N2}</td><td class='amount'>{invoice.Total:N2}</td></tr>");
        }

        sb.AppendLine("</tbody>");

        // Totals
        sb.AppendLine("<tfoot>");
        sb.AppendLine($"<tr><td colspan='3' class='amount'>Subtotal</td><td class='amount'>{invoice.SubTotal:N2}</td></tr>");
        if (invoice.DiscountAmount > 0)
            sb.AppendLine($"<tr><td colspan='3' class='amount'>Discount</td><td class='amount'>-{invoice.DiscountAmount:N2}</td></tr>");
        if (invoice.TaxAmount > 0)
            sb.AppendLine($"<tr><td colspan='3' class='amount'>Tax</td><td class='amount'>{invoice.TaxAmount:N2}</td></tr>");
        sb.AppendLine($"<tr class='total-row'><td colspan='3' class='amount'>Total ({safeCurrency})</td><td class='amount'>{invoice.Total:N2}</td></tr>");
        sb.AppendLine("</tfoot></table>");

        // Notes — ENCODE notes (admin-writable free-text field)
        if (!string.IsNullOrWhiteSpace(invoice.Notes))
        {
            var safeNotes = WebUtility.HtmlEncode(invoice.Notes);
            sb.AppendLine($"<p style='margin-top:20px;color:#666;'><em>Notes: {safeNotes}</em></p>");
        }

        sb.AppendLine("<hr style='margin-top:40px;border:none;border-top:1px solid #ddd;'/>");
        sb.AppendLine("<p style='text-align:center;color:#999;font-size:0.8em;'>Generated by NEXORA Billing Engine</p>");
        sb.AppendLine("</body></html>");

        // Return UTF-8 encoded HTML as a downloadable "PDF"
        // In production, swap this with a real HTML→PDF renderer (QuestPDF, Puppeteer, wkhtmltopdf)
        var pdfBytes = Encoding.UTF8.GetBytes(sb.ToString());

        return pdfBytes;
    }
}

