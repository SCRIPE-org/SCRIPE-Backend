// FILE-EXCEPTION: file length
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Queries.Billing.GetInvoicePdf;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Entitlements.Application.Queries.Billing.GetInvoicePdf;

/// <summary>
/// Handler for GetInvoicePdfQuery — generates a premium, branded PDF invoice using QuestPDF.
/// </summary>
public sealed class GetInvoicePdfQueryHandler : IRequestHandler<GetInvoicePdfQuery, Result<byte[]>>
{
    // ── Brand palette ──
    private const string BrandPrimary = "#6366F1"; // Indigo
    private const string BrandDark = "#312E81"; // Deep indigo
    private const string BrandAccent = "#8B5CF6"; // Violet
    private const string TextPrimary = "#111827";
    private const string TextSecondary = "#6B7280";
    private const string TextMuted = "#9CA3AF";
    private const string BorderColor = "#E5E7EB";
    private const string BgLight = "#F9FAFB";
    private const string SuccessGreen = "#059669";
    private const string WarningAmber = "#D97706";
    private const string DangerRed = "#DC2626";

    private readonly IInvoiceRepository _invoiceRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPermissionChecker _permissionChecker;

    static GetInvoicePdfQueryHandler()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public GetInvoicePdfQueryHandler(
        IInvoiceRepository invoiceRepo,
        ITenantInfoResolver tenantInfoResolver,
        IIdEncryptionService idEncryption,
        IPermissionChecker permissionChecker
    )
    {
        _invoiceRepo = invoiceRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _idEncryption = idEncryption;
        _permissionChecker = permissionChecker;
    }

    public async Task<Result<byte[]>> Handle(GetInvoicePdfQuery request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.InvoiceId);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid invoice ID.");
        var id = decryptedId.Value;

        var invoice = await _invoiceRepo.GetByIdAsync(id, ct);
        if (invoice == null || invoice.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, "Invoice not found.");

        // Ownership gate — see GetInvoiceByIdQueryHandler. A rendered PDF leaks
        // the same financial data as the JSON, so it needs the same boundary.
        if (!await _permissionChecker.CanAccessTenantAsync(invoice.TenantId, ct))
            return Error.NotFound(ErrorCodes.NotFound, "Invoice not found.");

        // Resolve tenant name for the invoice
        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(invoice.TenantId, ct);
        var tenantName = tenantInfo?.Name ?? "Customer";
        var tenantDomain = tenantInfo?.Code ?? "";

        var pdfBytes = Document
            .Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(0);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(10).FontColor(TextPrimary));

                    page.Header().Element(c => ComposeHeader(c, invoice, tenantName));
                    page.Content()
                        .Element(c => ComposeContent(c, invoice, tenantName, tenantDomain));
                    page.Footer().Element(ComposeFooter);
                });
            })
            .GeneratePdf();

        return pdfBytes;
    }

    // ═══════════════════════════════════════════════════════════════
    //  HEADER — Gradient banner with invoice title & status badge
    // ═══════════════════════════════════════════════════════════════
    private static void ComposeHeader(IContainer container, Invoice invoice, string tenantName)
    {
        container
            .Background(BrandDark)
            .Padding(30)
            .Row(row =>
            {
                // Left: Brand & invoice number
                row.RelativeItem()
                    .Column(column =>
                    {
                        column.Item().Text("SCRIPE").FontSize(24).Bold().FontColor(Colors.White);
                        column
                            .Item()
                            .PaddingTop(2)
                            .Text("Billing Engine")
                            .FontSize(10)
                            .FontColor(BrandAccent);
                        column
                            .Item()
                            .PaddingTop(16)
                            .Text($"Invoice #{invoice.InvoiceNumber}")
                            .FontSize(16)
                            .SemiBold()
                            .FontColor(Colors.White);
                        column
                            .Item()
                            .PaddingTop(4)
                            .Text($"Issued to {tenantName}")
                            .FontSize(10)
                            .FontColor(TextMuted);
                    });

                // Right: Status badge + date
                row.ConstantItem(140)
                    .AlignRight()
                    .AlignTop()
                    .Column(column =>
                    {
                        // Status badge
                        var (statusColor, statusBgColor) = GetStatusColors(
                            invoice.Status.ToString()
                        );
                        column
                            .Item()
                            .Background(statusBgColor)
                            .Border(0)
                            .Padding(6)
                            .PaddingHorizontal(14)
                            .AlignCenter()
                            .Text(invoice.Status.ToString().ToUpperInvariant())
                            .FontSize(11)
                            .Bold()
                            .FontColor(statusColor);

                        column
                            .Item()
                            .PaddingTop(12)
                            .AlignRight()
                            .Text(text =>
                            {
                                text.Span("Date: ").FontColor(TextMuted).FontSize(9);
                                text.Span($"{invoice.CreatedAt:MMM dd, yyyy}")
                                    .FontColor(Colors.White)
                                    .FontSize(9);
                            });
                        column
                            .Item()
                            .PaddingTop(3)
                            .AlignRight()
                            .Text(text =>
                            {
                                text.Span("Due: ").FontColor(TextMuted).FontSize(9);
                                text.Span($"{invoice.DueDate:MMM dd, yyyy}")
                                    .FontColor(Colors.White)
                                    .FontSize(9);
                            });
                        if (invoice.PaidAt.HasValue)
                        {
                            column
                                .Item()
                                .PaddingTop(3)
                                .AlignRight()
                                .Text(text =>
                                {
                                    text.Span("Paid: ").FontColor(TextMuted).FontSize(9);
                                    text.Span($"{invoice.PaidAt.Value:MMM dd, yyyy}")
                                        .FontColor(SuccessGreen)
                                        .FontSize(9);
                                });
                        }
                    });
            });
    }

    // ═══════════════════════════════════════════════════════════════
    //  CONTENT — Bill to, line items table, totals, notes
    // ═══════════════════════════════════════════════════════════════
    private static void ComposeContent(
        IContainer container,
        Invoice invoice,
        string tenantName,
        string tenantDomain
    )
    {
        container
            .Padding(30)
            .Column(column =>
            {
                column.Spacing(8);

                // ── Bill To / Invoice Details side-by-side ──
                column
                    .Item()
                    .Row(row =>
                    {
                        // Bill To
                        row.RelativeItem()
                            .Background(BgLight)
                            .Border(1)
                            .BorderColor(BorderColor)
                            .Padding(16)
                            .Column(col =>
                            {
                                col.Item()
                                    .Text("BILL TO")
                                    .FontSize(8)
                                    .Bold()
                                    .FontColor(BrandPrimary)
                                    .LetterSpacing(1);
                                col.Item().PaddingTop(6).Text(tenantName).FontSize(12).SemiBold();
                                if (!string.IsNullOrWhiteSpace(tenantDomain))
                                    col.Item()
                                        .PaddingTop(2)
                                        .Text(tenantDomain)
                                        .FontSize(9)
                                        .FontColor(TextSecondary);
                            });

                        row.ConstantItem(20); // spacer

                        // Invoice details
                        row.RelativeItem()
                            .Background(BgLight)
                            .Border(1)
                            .BorderColor(BorderColor)
                            .Padding(16)
                            .Column(col =>
                            {
                                col.Item()
                                    .Text("INVOICE DETAILS")
                                    .FontSize(8)
                                    .Bold()
                                    .FontColor(BrandPrimary)
                                    .LetterSpacing(1);
                                col.Item()
                                    .PaddingTop(6)
                                    .Row(r =>
                                    {
                                        r.RelativeItem()
                                            .Text("Invoice #")
                                            .FontSize(9)
                                            .FontColor(TextSecondary);
                                        r.RelativeItem()
                                            .AlignRight()
                                            .Text(invoice.InvoiceNumber)
                                            .FontSize(9)
                                            .SemiBold();
                                    });
                                col.Item()
                                    .PaddingTop(3)
                                    .Row(r =>
                                    {
                                        r.RelativeItem()
                                            .Text("Billing Cycle")
                                            .FontSize(9)
                                            .FontColor(TextSecondary);
                                        r.RelativeItem()
                                            .AlignRight()
                                            .Text(invoice.BillingCycle.ToString())
                                            .FontSize(9)
                                            .SemiBold();
                                    });
                                col.Item()
                                    .PaddingTop(3)
                                    .Row(r =>
                                    {
                                        r.RelativeItem()
                                            .Text("Currency")
                                            .FontSize(9)
                                            .FontColor(TextSecondary);
                                        r.RelativeItem()
                                            .AlignRight()
                                            .Text(invoice.Currency.ToString())
                                            .FontSize(9)
                                            .SemiBold();
                                    });
                            });
                    });

                column.Item().PaddingTop(12);

                // ── Line Items Table ──
                column
                    .Item()
                    .Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(35); // #
                            columns.RelativeColumn(4); // Description
                            columns.RelativeColumn(); // Qty
                            columns.RelativeColumn(1.2f); // Unit Price
                            columns.RelativeColumn(1.2f); // Total
                        });

                        // Table Header
                        table.Header(header =>
                        {
                            header
                                .Cell()
                                .Background(BrandDark)
                                .Padding(8)
                                .Text("#")
                                .FontSize(9)
                                .Bold()
                                .FontColor(Colors.White);
                            header
                                .Cell()
                                .Background(BrandDark)
                                .Padding(8)
                                .Text("Description")
                                .FontSize(9)
                                .Bold()
                                .FontColor(Colors.White);
                            header
                                .Cell()
                                .Background(BrandDark)
                                .Padding(8)
                                .AlignRight()
                                .Text("Qty")
                                .FontSize(9)
                                .Bold()
                                .FontColor(Colors.White);
                            header
                                .Cell()
                                .Background(BrandDark)
                                .Padding(8)
                                .AlignRight()
                                .Text("Unit Price")
                                .FontSize(9)
                                .Bold()
                                .FontColor(Colors.White);
                            header
                                .Cell()
                                .Background(BrandDark)
                                .Padding(8)
                                .AlignRight()
                                .Text("Total")
                                .FontSize(9)
                                .Bold()
                                .FontColor(Colors.White);
                        });

                        // Table Body
                        if (invoice.LineItems is { Count: > 0 })
                        {
                            var idx = 1;
                            foreach (var item in invoice.LineItems)
                            {
                                var isEven = idx % 2 == 0;
                                BodyCell(table, $"{idx}", isEven);
                                BodyCell(table, item.Description, isEven);
                                BodyCellRight(table, item.Quantity.ToString(), isEven);
                                BodyCellRight(table, $"{item.UnitPrice:N2}", isEven);
                                BodyCellRight(table, $"{item.Total:N2}", isEven, true);
                                idx++;
                            }
                        }
                        else
                        {
                            // Fallback single row
                            BodyCell(table, "1", false);
                            BodyCell(table, "Subscription", false);
                            BodyCellRight(table, "1", false);
                            BodyCellRight(table, $"{invoice.Total:N2}", false);
                            BodyCellRight(table, $"{invoice.Total:N2}", false, true);
                        }
                    });

                column.Item().PaddingTop(10);

                // ── Totals Section (right-aligned) ──
                column
                    .Item()
                    .AlignRight()
                    .Width(240)
                    .Column(totalsCol =>
                    {
                        // Subtotal
                        TotalRow(totalsCol, "Subtotal", $"{invoice.SubTotal:N2}", false);

                        if (invoice.DiscountAmount > 0)
                            TotalRow(
                                totalsCol,
                                "Discount",
                                $"-{invoice.DiscountAmount:N2}",
                                false,
                                DangerRed
                            );

                        if (invoice.TaxAmount > 0)
                            TotalRow(totalsCol, "Tax", $"{invoice.TaxAmount:N2}", false);

                        // Divider
                        totalsCol
                            .Item()
                            .PaddingVertical(4)
                            .LineHorizontal(1)
                            .LineColor(BorderColor);

                        // Grand total
                        totalsCol
                            .Item()
                            .Background(BrandDark)
                            .Padding(10)
                            .Row(r =>
                            {
                                r.RelativeItem()
                                    .Text($"TOTAL ({invoice.Currency})")
                                    .FontSize(11)
                                    .Bold()
                                    .FontColor(Colors.White);
                                r.ConstantItem(100)
                                    .AlignRight()
                                    .Text($"{invoice.Total:N2}")
                                    .FontSize(14)
                                    .Bold()
                                    .FontColor(Colors.White);
                            });
                    });

                // ── Notes ──
                if (!string.IsNullOrWhiteSpace(invoice.Notes))
                {
                    column
                        .Item()
                        .PaddingTop(20)
                        .Background(BgLight)
                        .Border(1)
                        .BorderColor(BorderColor)
                        .Padding(14)
                        .Column(notesCol =>
                        {
                            notesCol
                                .Item()
                                .Text("NOTES")
                                .FontSize(8)
                                .Bold()
                                .FontColor(BrandPrimary)
                                .LetterSpacing(1);
                            notesCol
                                .Item()
                                .PaddingTop(5)
                                .Text(invoice.Notes)
                                .FontSize(9)
                                .FontColor(TextSecondary);
                        });
                }

                // ── Payment confirmation banner (if paid) ──
                if (invoice.Status == Entitlements.Domain.Entities.InvoiceStatus.Paid)
                {
                    column
                        .Item()
                        .PaddingTop(20)
                        .Background("#F0FDF4")
                        .Border(1)
                        .BorderColor("#BBF7D0")
                        .Padding(14)
                        .Row(r =>
                        {
                            r.ConstantItem(24)
                                .AlignMiddle()
                                .Text("✓")
                                .FontSize(16)
                                .FontColor(SuccessGreen);
                            r.RelativeItem()
                                .AlignMiddle()
                                .PaddingLeft(8)
                                .Column(c =>
                                {
                                    c.Item()
                                        .Text("Payment Received")
                                        .FontSize(11)
                                        .SemiBold()
                                        .FontColor("#065F46");
                                    c.Item()
                                        .PaddingTop(2)
                                        .Text(
                                            $"Paid on {invoice.PaidAt:MMM dd, yyyy}. Thank you for your business."
                                        )
                                        .FontSize(9)
                                        .FontColor("#166534");
                                });
                        });
                }
            });
    }

    // ═══════════════════════════════════════════════════════════════
    //  FOOTER
    // ═══════════════════════════════════════════════════════════════
    private static void ComposeFooter(IContainer container)
    {
        container
            .BorderTop(1)
            .BorderColor(BorderColor)
            .Padding(16)
            .PaddingHorizontal(30)
            .Row(row =>
            {
                row.RelativeItem()
                    .Column(col =>
                    {
                        col.Item()
                            .Text("SCRIPE Billing Engine")
                            .FontSize(8)
                            .SemiBold()
                            .FontColor(BrandPrimary);
                        col.Item()
                            .PaddingTop(2)
                            .Text("This is a system-generated invoice. No signature required.")
                            .FontSize(7)
                            .FontColor(TextMuted);
                    });
                row.ConstantItem(100)
                    .AlignRight()
                    .AlignBottom()
                    .Text(text =>
                    {
                        text.Span("Page ").FontSize(8).FontColor(TextMuted);
                        text.CurrentPageNumber().FontSize(8).FontColor(TextSecondary);
                        text.Span(" / ").FontSize(8).FontColor(TextMuted);
                        text.TotalPages().FontSize(8).FontColor(TextSecondary);
                    });
            });
    }

    // ═══════════════════════════════════════════════════════════════
    //  TABLE CELL HELPERS (using IContainer to avoid version-specific types)
    // ═══════════════════════════════════════════════════════════════
    private static void BodyCell(TableDescriptor table, string text, bool isEven)
    {
        var cell = table.Cell();
        var styled = isEven
            ? cell.Background(BgLight).BorderBottom(1).BorderColor(BorderColor).Padding(8)
            : cell.BorderBottom(1).BorderColor(BorderColor).Padding(8);
        styled.Text(text).FontSize(9).FontColor(TextPrimary);
    }

    private static void BodyCellRight(
        TableDescriptor table,
        string text,
        bool isEven,
        bool bold = false
    )
    {
        var cell = table.Cell();
        var styled = isEven
            ? cell.Background(BgLight)
                .BorderBottom(1)
                .BorderColor(BorderColor)
                .Padding(8)
                .AlignRight()
            : cell.BorderBottom(1).BorderColor(BorderColor).Padding(8).AlignRight();
        var textStyled = styled.Text(text).FontSize(9).FontColor(TextPrimary);
        if (bold)
            textStyled.SemiBold();
    }

    // ═══════════════════════════════════════════════════════════════
    //  TOTAL ROW HELPER
    // ═══════════════════════════════════════════════════════════════
    private static void TotalRow(
        ColumnDescriptor col,
        string label,
        string value,
        bool bold,
        string? valueColor = null
    )
    {
        col.Item()
            .PaddingVertical(3)
            .Row(r =>
            {
                var labelText = r.RelativeItem().Text(label).FontSize(10).FontColor(TextSecondary);
                if (bold)
                    labelText.SemiBold();

                var valueText = r.ConstantItem(100)
                    .AlignRight()
                    .Text(value)
                    .FontSize(10)
                    .FontColor(valueColor ?? TextPrimary);
                if (bold)
                    valueText.SemiBold();
            });
    }

    // ═══════════════════════════════════════════════════════════════
    //  STATUS COLOR RESOLVER
    // ═══════════════════════════════════════════════════════════════
    private static (string textColor, string bgColor) GetStatusColors(string status) =>
        status switch
        {
            "Paid" => ("#065F46", "#D1FAE5"),
            "Overdue" => ("#991B1B", "#FEE2E2"),
            "Void" => ("#374151", "#E5E7EB"),
            "Refunded" => ("#1E40AF", "#DBEAFE"),
            "Draft" => ("#6B7280", "#F3F4F6"),
            _ => ("#92400E", "#FEF3C7"), // Pending
        };
}
