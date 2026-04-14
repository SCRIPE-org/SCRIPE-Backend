using System.Net;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Domain.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Entitlements.Application.Queries;

/// <summary>
/// Handler for GetInvoicePdfQuery — generates a real PDF invoice using QuestPDF.
/// </summary>
public sealed class GetInvoicePdfQueryHandler : IQueryHandler<GetInvoicePdfQuery, byte[]>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IIdEncryptionService _idEncryption;

    static GetInvoicePdfQueryHandler()
    {
        // Set Community license for QuestPDF
        QuestPDF.Settings.License = LicenseType.Community;
    }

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

        var pdfBytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(2, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(11));

                page.Header().Element(c => ComposeHeader(c, invoice!));
                page.Content().Element(c => ComposeContent(c, invoice!));
                page.Footer().Element(c => ComposeFooter(c));
            });
        }).GeneratePdf();

        return pdfBytes;
    }

    private void ComposeHeader(IContainer container, Entitlements.Domain.Entities.Invoice invoice)
    {
        container.Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Item().Text($"Invoice #{invoice.InvoiceNumber}").FontSize(20).SemiBold().FontColor(Colors.Blue.Darken2);
                column.Item().Text(text =>
                {
                    text.Span("Date: ").SemiBold();
                    text.Span($"{invoice.CreatedAt:yyyy-MM-dd}");
                });
                column.Item().Text(text =>
                {
                    text.Span("Due: ").SemiBold();
                    text.Span($"{invoice.DueDate:yyyy-MM-dd}");
                });
            });

            row.ConstantItem(100).AlignRight().Column(column =>
            {
                var color = invoice.Status.ToString() switch
                {
                    "Paid" => Colors.Green.Darken2,
                    "Overdue" => Colors.Red.Darken2,
                    _ => Colors.Orange.Darken2
                };
                column.Item().Text(invoice.Status.ToString()).FontSize(14).SemiBold().FontColor(color);
            });
        });
    }

    private void ComposeContent(IContainer container, Entitlements.Domain.Entities.Invoice invoice)
    {
        container.PaddingVertical(1, Unit.Centimetre).Column(column =>
        {
            column.Spacing(5);

            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(3);
                    columns.RelativeColumn();
                    columns.RelativeColumn();
                    columns.RelativeColumn();
                });

                table.Header(header =>
                {
                    header.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingBottom(5).Text("Description").SemiBold();
                    header.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingBottom(5).AlignRight().Text("Qty").SemiBold();
                    header.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingBottom(5).AlignRight().Text("Unit Price").SemiBold();
                    header.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingBottom(5).AlignRight().Text("Total").SemiBold();
                });

                if (invoice.LineItems is { Count: > 0 })
                {
                    foreach (var item in invoice.LineItems)
                    {
                        table.Cell().PaddingBottom(5).Text(item.Description);
                        table.Cell().PaddingBottom(5).AlignRight().Text(item.Quantity.ToString());
                        table.Cell().PaddingBottom(5).AlignRight().Text($"{item.UnitPrice:N2}");
                        table.Cell().PaddingBottom(5).AlignRight().Text($"{item.Total:N2}");
                    }
                }
                else
                {
                    table.Cell().PaddingBottom(5).Text("Subscription");
                    table.Cell().PaddingBottom(5).AlignRight().Text("1");
                    table.Cell().PaddingBottom(5).AlignRight().Text($"{invoice.Total:N2}");
                    table.Cell().PaddingBottom(5).AlignRight().Text($"{invoice.Total:N2}");
                }
            });

            column.Item().PaddingTop(15).AlignRight().Column(subColumn =>
            {
                subColumn.Item().Text($"Subtotal: {invoice.SubTotal:N2}");
                if (invoice.DiscountAmount > 0)
                    subColumn.Item().Text($"Discount: -{invoice.DiscountAmount:N2}").FontColor(Colors.Red.Medium);
                if (invoice.TaxAmount > 0)
                    subColumn.Item().Text($"Tax: {invoice.TaxAmount:N2}");
                subColumn.Item().PaddingTop(5).Text($"Total ({invoice.Currency}): {invoice.Total:N2}").FontSize(14).SemiBold();
            });

            if (!string.IsNullOrWhiteSpace(invoice.Notes))
            {
                column.Item().PaddingTop(25).Text("Notes:").SemiBold();
                column.Item().Text(invoice.Notes);
            }
        });
    }

    private void ComposeFooter(IContainer container)
    {
        container.AlignCenter().Text(x =>
        {
            x.Span("Page ");
            x.CurrentPageNumber();
            x.Span(" of ");
            x.TotalPages();
            x.Span("  •  Generated by NEXORA Billing Engine").FontSize(9).FontColor(Colors.Grey.Medium);
        });
    }
}

