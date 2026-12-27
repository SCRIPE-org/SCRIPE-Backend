using System.Globalization;
using Core.Application.Documents;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Core.Infrastructure.Documents;

public sealed partial class QuestPdfDocumentRenderer
{
    private static void BuildTransactionalHeader(
        IContainer container,
        TransactionalDocumentModel model,
        ResolvedDocumentPalette palette
    )
    {
        container
            .PaddingBottom(10)
            .Column(col =>
            {
                col.Item()
                    .Background(Color.FromHex(palette.PrimaryHex))
                    .Padding(12)
                    .Row(row =>
                    {
                        BuildBrandMark(row, palette);

                        row.AutoItem()
                            .AlignMiddle()
                            .Column(right =>
                            {
                                right
                                    .Item()
                                    .Text(model.Title)
                                    .Bold()
                                    .FontSize(13)
                                    .FontColor(Color.FromHex(palette.PrimaryInkHex));

                                right
                                    .Item()
                                    .Text($"#{model.DocumentNumber}")
                                    .FontSize(8.5f)
                                    .FontColor(Color.FromHex(palette.PrimaryInkHex));
                            });
                    });

                col.Item().Height(3).Background(Color.FromHex(palette.AccentHex));

                col.Item()
                    .Background(Color.FromHex(NexusDocumentPalette.LightGroundHex))
                    .BorderBottom(0.75f)
                    .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                    .PaddingHorizontal(12)
                    .PaddingVertical(7)
                    .Row(row =>
                    {
                        row.RelativeItem()
                            .Text(text =>
                            {
                                text.Span(palette.IsRtl ? "تاريخ الإصدار: " : "Issued: ")
                                    .Bold()
                                    .FontSize(8)
                                    .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                                text.Span(
                                        model.IssuedAtUtc.ToString(
                                            "yyyy-MM-dd",
                                            CultureInfo.InvariantCulture
                                        )
                                    )
                                    .FontSize(8);

                                if (model.DueAtUtc.HasValue)
                                {
                                    text.Span("   •   ")
                                        .FontSize(8)
                                        .FontColor(Color.FromHex(NexusDocumentPalette.HairlineHex));
                                    text.Span(palette.IsRtl ? "تاريخ الاستحقاق: " : "Due: ")
                                        .Bold()
                                        .FontSize(8)
                                        .FontColor(
                                            Color.FromHex(NexusDocumentPalette.TextMutedHex)
                                        );
                                    text.Span(
                                            model.DueAtUtc.Value.ToString(
                                                "yyyy-MM-dd",
                                                CultureInfo.InvariantCulture
                                            )
                                        )
                                        .FontSize(8);
                                }

                                if (!string.IsNullOrWhiteSpace(model.PaymentReference))
                                {
                                    text.Span("   •   ")
                                        .FontSize(8)
                                        .FontColor(Color.FromHex(NexusDocumentPalette.HairlineHex));
                                    text.Span(palette.IsRtl ? "مرجع الدفع: " : "Ref: ")
                                        .Bold()
                                        .FontSize(8)
                                        .FontColor(
                                            Color.FromHex(NexusDocumentPalette.TextMutedHex)
                                        );
                                    text.Span(model.PaymentReference).FontSize(8);
                                }
                            });

                        if (!string.IsNullOrWhiteSpace(model.StatusLabel))
                        {
                            var (badgeBg, badgeInk) =
                                model.IsOverdueOrVoidStatus
                                    ? (
                                        NexusDocumentPalette.DestructiveSoftFillHex,
                                        NexusDocumentPalette.DestructiveHex
                                    )
                                : model.IsPaidStatus ? (palette.AccentHex, palette.AccentInkHex)
                                : (
                                    NexusDocumentPalette.SurfaceSubtleHex,
                                    NexusDocumentPalette.TextPrimaryHex
                                );

                            row.AutoItem()
                                .AlignMiddle()
                                .Background(Color.FromHex(badgeBg))
                                .PaddingHorizontal(8)
                                .PaddingVertical(2.5f)
                                .Text(model.StatusLabel)
                                .Bold()
                                .FontSize(8)
                                .FontColor(Color.FromHex(badgeInk));
                        }
                    });
            });
    }

    private void BuildTransactionalBody(
        IContainer container,
        TransactionalDocumentModel model,
        ResolvedDocumentPalette palette
    )
    {
        container.Column(col =>
        {
            col.Spacing(10);

            col.Item()
                .Row(row =>
                {
                    row.Spacing(10);
                    row.RelativeItem()
                        .Element(c =>
                            BuildContactCard(
                                c,
                                palette.IsRtl ? "المُصدر" : "From",
                                model.Issuer,
                                palette
                            )
                        );
                    row.RelativeItem()
                        .Element(c =>
                            BuildContactCard(
                                c,
                                GetRecipientHeading(model.Kind, palette.IsRtl),
                                model.Recipient,
                                palette
                            )
                        );
                });

            if (model.MetadataFields is { Count: > 0 })
            {
                col.Item().Element(c => BuildMetadataGrid(c, model.MetadataFields));
            }

            if (model.LineItems.Count > 0)
            {
                col.Item().Element(c => BuildLineItemsTable(c, model, palette));
            }

            col.Item()
                .Row(row =>
                {
                    row.Spacing(10);

                    row.RelativeItem(1.2f)
                        .Column(left =>
                        {
                            if (
                                !string.IsNullOrWhiteSpace(model.PaymentMethod)
                                || model.PaidAtUtc.HasValue
                            )
                            {
                                left.Item()
                                    .Border(0.75f)
                                    .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                                    .Background(Color.FromHex(NexusDocumentPalette.LightGroundHex))
                                    .Padding(8)
                                    .Column(pay =>
                                    {
                                        pay.Item()
                                            .Text(
                                                palette.IsRtl ? "تفاصيل السداد" : "Payment Details"
                                            )
                                            .Bold()
                                            .FontSize(8.5f);
                                        if (!string.IsNullOrWhiteSpace(model.PaymentMethod))
                                        {
                                            pay.Item()
                                                .PaddingTop(2)
                                                .Text(model.PaymentMethod)
                                                .FontSize(8);
                                        }
                                        if (model.PaidAtUtc.HasValue)
                                        {
                                            pay.Item()
                                                .PaddingTop(2)
                                                .Text(
                                                    $"{(palette.IsRtl ? "تاريخ الدفع:" : "Paid:")} {model.PaidAtUtc.Value:yyyy-MM-dd HH:mm} UTC"
                                                )
                                                .FontSize(7.8f)
                                                .FontColor(
                                                    Color.FromHex(NexusDocumentPalette.TextMutedHex)
                                                );
                                        }
                                    });
                            }

                            var qrBytes = TryGenerateQrPngBytes(model.VerificationQrPayload);
                            if (
                                qrBytes is not null
                                || !string.IsNullOrWhiteSpace(model.VerificationCode)
                            )
                            {
                                left.Item()
                                    .PaddingTop(6)
                                    .Border(0.75f)
                                    .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                                    .Padding(8)
                                    .Row(qrRow =>
                                    {
                                        if (qrBytes is not null)
                                        {
                                            qrRow.AutoItem().Width(56).Height(56).Image(qrBytes);
                                        }

                                        qrRow
                                            .RelativeItem()
                                            .PaddingHorizontal(8)
                                            .AlignMiddle()
                                            .Column(vc =>
                                            {
                                                vc.Item()
                                                    .Text(
                                                        palette.IsRtl
                                                            ? "رمز التحقق"
                                                            : "Verification"
                                                    )
                                                    .Bold()
                                                    .FontSize(8);
                                                if (
                                                    !string.IsNullOrWhiteSpace(
                                                        model.VerificationCode
                                                    )
                                                )
                                                {
                                                    vc.Item()
                                                        .PaddingTop(2)
                                                        .Text(model.VerificationCode)
                                                        .FontSize(8)
                                                        .FontColor(
                                                            Color.FromHex(
                                                                palette.LightAccentTextHex
                                                            )
                                                        );
                                                }
                                            });
                                    });
                            }
                        });

                    row.RelativeItem(1f).Element(c => BuildTotalsCard(c, model, palette));
                });

            if (model.Notes is { Count: > 0 })
            {
                col.Item()
                    .Border(0.75f)
                    .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                    .Background(Color.FromHex(NexusDocumentPalette.LightGroundHex))
                    .Padding(8)
                    .Column(notes =>
                    {
                        notes
                            .Item()
                            .Text(palette.IsRtl ? "ملاحظات" : "Notes")
                            .Bold()
                            .FontSize(8.5f);
                        foreach (var note in model.Notes)
                        {
                            notes
                                .Item()
                                .PaddingTop(2)
                                .Text(note)
                                .FontSize(8)
                                .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                        }
                    });
            }

            if (model.Footnotes is { Count: > 0 })
            {
                col.Item().Element(c => BuildFootnotesBlock(c, model.Footnotes));
            }
        });
    }

    private void BuildCertificateBody(
        IContainer container,
        TransactionalDocumentModel model,
        ResolvedDocumentPalette palette
    )
    {
        var qrBytes = TryGenerateQrPngBytes(model.VerificationQrPayload);

        container
            .Border(2f)
            .BorderColor(Color.FromHex(palette.PrimaryHex))
            .Padding(4)
            .Border(1f)
            .BorderColor(Color.FromHex(palette.AccentHex))
            .Padding(22)
            .Column(col =>
            {
                col.Item()
                    .Background(Color.FromHex(palette.PrimaryHex))
                    .Padding(10)
                    .Row(row =>
                    {
                        BuildBrandMark(row, palette);
                        row.AutoItem()
                            .AlignMiddle()
                            .Background(Color.FromHex(palette.AccentHex))
                            .PaddingHorizontal(8)
                            .PaddingVertical(3)
                            .Text($"#{model.DocumentNumber}")
                            .Bold()
                            .FontSize(8.5f)
                            .FontColor(Color.FromHex(palette.AccentInkHex));
                    });

                col.Item()
                    .PaddingTop(24)
                    .AlignCenter()
                    .Text(model.Title)
                    .Bold()
                    .FontSize(22)
                    .FontColor(Color.FromHex(palette.PrimaryHex));

                if (!string.IsNullOrWhiteSpace(model.Subtitle))
                {
                    col.Item()
                        .PaddingTop(4)
                        .AlignCenter()
                        .Text(model.Subtitle)
                        .FontSize(11)
                        .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                }

                col.Item()
                    .PaddingTop(18)
                    .AlignCenter()
                    .Text(model.Recipient.Name)
                    .Bold()
                    .FontSize(20)
                    .FontColor(Color.FromHex(palette.LightAccentTextHex));

                if (model.MetadataFields is { Count: > 0 })
                {
                    col.Item()
                        .PaddingTop(16)
                        .AlignCenter()
                        .Width(520)
                        .Element(c => BuildMetadataGrid(c, model.MetadataFields));
                }

                if (model.Notes is { Count: > 0 })
                {
                    col.Item()
                        .PaddingTop(14)
                        .AlignCenter()
                        .Width(520)
                        .Column(notes =>
                        {
                            foreach (var note in model.Notes)
                            {
                                notes
                                    .Item()
                                    .AlignCenter()
                                    .Text(note)
                                    .FontSize(9.5f)
                                    .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                            }
                        });
                }

                col.Item()
                    .ExtendVertical()
                    .AlignBottom()
                    .Row(bottom =>
                    {
                        bottom
                            .RelativeItem()
                            .AlignBottom()
                            .Column(left =>
                            {
                                left.Item().Text(model.Issuer.Name).Bold().FontSize(10);
                                left.Item()
                                    .Text(
                                        $"{(palette.IsRtl ? "تاريخ الإصدار:" : "Issued:")} {model.IssuedAtUtc:yyyy-MM-dd}"
                                    )
                                    .FontSize(8.5f)
                                    .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                                if (!string.IsNullOrWhiteSpace(model.VerificationCode))
                                {
                                    left.Item()
                                        .PaddingTop(2)
                                        .Text(model.VerificationCode)
                                        .Bold()
                                        .FontSize(8)
                                        .FontColor(Color.FromHex(palette.LightAccentTextHex));
                                }
                            });

                        if (qrBytes is not null)
                        {
                            bottom.AutoItem().Width(64).Height(64).Image(qrBytes);
                        }
                    });
            });
    }

    private static void BuildContactCard(
        IContainer container,
        string heading,
        TransactionalContactBlock contact,
        ResolvedDocumentPalette palette
    )
    {
        container
            .Border(0.75f)
            .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
            .Background(Color.FromHex(NexusDocumentPalette.SurfaceWhiteHex))
            .Padding(9)
            .Column(col =>
            {
                col.Item()
                    .Text(heading)
                    .Bold()
                    .FontSize(7.5f)
                    .FontColor(Color.FromHex(palette.LightAccentTextHex));
                col.Item().PaddingTop(2).Text(contact.Name).Bold().FontSize(10);

                if (
                    !string.IsNullOrWhiteSpace(contact.LegalName)
                    && !contact.LegalName.Equals(contact.Name, StringComparison.OrdinalIgnoreCase)
                )
                {
                    col.Item()
                        .Text(contact.LegalName)
                        .FontSize(8)
                        .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                }

                if (!string.IsNullOrWhiteSpace(contact.TaxRegistrationNumber))
                {
                    col.Item()
                        .Text(
                            $"{(palette.IsRtl ? "الرقم الضريبي:" : "Tax ID:")} {contact.TaxRegistrationNumber}"
                        )
                        .FontSize(7.8f);
                }

                if (!string.IsNullOrWhiteSpace(contact.AddressLine1))
                {
                    col.Item()
                        .Text(contact.AddressLine1)
                        .FontSize(7.8f)
                        .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                }

                var cityCountry = string.Join(
                    ", ",
                    new[] { contact.City, contact.Country }.Where(x => !string.IsNullOrWhiteSpace(x))
                );
                if (!string.IsNullOrWhiteSpace(cityCountry))
                {
                    col.Item()
                        .Text(cityCountry)
                        .FontSize(7.8f)
                        .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                }

                if (!string.IsNullOrWhiteSpace(contact.Email))
                {
                    col.Item()
                        .Text(contact.Email)
                        .FontSize(7.8f)
                        .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                }
            });
    }

    private static void BuildMetadataGrid(
        IContainer container,
        IReadOnlyList<KeyValuePair<string, string>> fields
    )
    {
        container
            .Border(0.75f)
            .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
            .Background(Color.FromHex(NexusDocumentPalette.LightGroundHex))
            .Padding(8)
            .Table(table =>
            {
                table.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn();
                    cols.RelativeColumn();
                });

                foreach (var kv in fields)
                {
                    table
                        .Cell()
                        .PaddingVertical(2)
                        .Text(kv.Key)
                        .Bold()
                        .FontSize(8)
                        .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                    table.Cell().PaddingVertical(2).Text(kv.Value).FontSize(8);
                }
            });
    }

    private static void BuildLineItemsTable(
        IContainer container,
        TransactionalDocumentModel model,
        ResolvedDocumentPalette palette
    )
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(cols =>
            {
                cols.RelativeColumn(3.2f);
                cols.RelativeColumn(1f);
                cols.RelativeColumn(1.2f);
                cols.RelativeColumn(1.3f);
            });

            table.Header(header =>
            {
                string[] headers = palette.IsRtl
                    ? ["البند", "الكمية", "سعر الوحدة", "الإجمالي"]
                    : ["Description", "Qty", "Unit Price", "Amount"];

                foreach (var h in headers)
                {
                    header
                        .Cell()
                        .Background(Color.FromHex(palette.PrimaryHex))
                        .PaddingHorizontal(6)
                        .PaddingVertical(5)
                        .Text(h)
                        .Bold()
                        .FontSize(8)
                        .FontColor(Color.FromHex(palette.PrimaryInkHex));
                }
            });

            for (var i = 0; i < model.LineItems.Count; i++)
            {
                var item = model.LineItems[i];
                var bg =
                    i % 2 == 0
                        ? NexusDocumentPalette.SurfaceWhiteHex
                        : NexusDocumentPalette.LightGroundHex;

                table
                    .Cell()
                    .Background(Color.FromHex(bg))
                    .BorderBottom(0.5f)
                    .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                    .Padding(5)
                    .Text(item.Description)
                    .FontSize(8.2f);

                table
                    .Cell()
                    .Background(Color.FromHex(bg))
                    .BorderBottom(0.5f)
                    .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                    .Padding(5)
                    .Text(item.Quantity.ToString("0.##", CultureInfo.InvariantCulture))
                    .FontSize(8.2f);

                table
                    .Cell()
                    .Background(Color.FromHex(bg))
                    .BorderBottom(0.5f)
                    .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                    .Padding(5)
                    .Text(FormatMoney(item.UnitPrice, model.CurrencyCode))
                    .FontSize(8.2f);

                var amountText = item.IsDeduction
                    ? $"-{FormatMoney(Math.Abs(item.LineTotal), model.CurrencyCode)}"
                    : FormatMoney(item.LineTotal, model.CurrencyCode);

                table
                    .Cell()
                    .Background(Color.FromHex(bg))
                    .BorderBottom(0.5f)
                    .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                    .Padding(5)
                    .Text(amountText)
                    .Bold()
                    .FontSize(8.2f)
                    .FontColor(
                        Color.FromHex(
                            item.IsDeduction
                                ? NexusDocumentPalette.DestructiveHex
                                : NexusDocumentPalette.TextPrimaryHex
                        )
                    );
            }
        });
    }

    private static void BuildTotalsCard(
        IContainer container,
        TransactionalDocumentModel model,
        ResolvedDocumentPalette palette
    )
    {
        container
            .Border(0.75f)
            .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
            .Background(Color.FromHex(NexusDocumentPalette.LightGroundHex))
            .Padding(10)
            .Column(col =>
            {
                col.Spacing(4);

                AddTotalLine(
                    col,
                    palette.IsRtl ? "المجموع الفرعي" : "Subtotal",
                    FormatMoney(model.Subtotal, model.CurrencyCode),
                    bold: false
                );

                if (model.DiscountTotal > 0m)
                {
                    AddTotalLine(
                        col,
                        palette.IsRtl ? "الخصم" : "Discount",
                        $"-{FormatMoney(model.DiscountTotal, model.CurrencyCode)}",
                        bold: false
                    );
                }

                if (model.TaxTotal > 0m)
                {
                    AddTotalLine(
                        col,
                        model.TaxLabel ?? (palette.IsRtl ? "الضريبة" : "Tax"),
                        FormatMoney(model.TaxTotal, model.CurrencyCode),
                        bold: false
                    );
                }

                if (model.AdditionalBreakdown is { Count: > 0 })
                {
                    foreach (var line in model.AdditionalBreakdown)
                    {
                        AddTotalLine(
                            col,
                            line.Label,
                            FormatMoney(line.Amount, model.CurrencyCode),
                            bold: line.IsHighlight
                        );
                    }
                }

                col.Item()
                    .PaddingTop(4)
                    .BorderTop(1f)
                    .BorderColor(Color.FromHex(palette.PrimaryHex))
                    .PaddingTop(5)
                    .Row(row =>
                    {
                        row.RelativeItem()
                            .Text(palette.IsRtl ? "الإجمالي المستحق" : "Total")
                            .Bold()
                            .FontSize(10)
                            .FontColor(Color.FromHex(palette.PrimaryHex));

                        row.AutoItem()
                            .Text(FormatMoney(model.Total, model.CurrencyCode))
                            .Bold()
                            .FontSize(11)
                            .FontColor(Color.FromHex(palette.LightAccentTextHex));
                    });

                if (model.AmountPaid.HasValue)
                {
                    AddTotalLine(
                        col,
                        palette.IsRtl ? "المدفوع" : "Amount Paid",
                        FormatMoney(model.AmountPaid.Value, model.CurrencyCode),
                        bold: false
                    );
                }

                if (model.BalanceDue.HasValue)
                {
                    AddTotalLine(
                        col,
                        palette.IsRtl ? "الرصيد المتبقي" : "Balance Due",
                        FormatMoney(model.BalanceDue.Value, model.CurrencyCode),
                        bold: true
                    );
                }
            });
    }

    private static void AddTotalLine(ColumnDescriptor col, string label, string value, bool bold)
    {
        col.Item()
            .Row(row =>
            {
                var left = row.RelativeItem()
                    .Text(label)
                    .FontSize(8.2f)
                    .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                var right = row.AutoItem().Text(value).FontSize(8.2f);
                if (bold)
                {
                    left.Bold();
                    right.Bold();
                }
            });
    }

    private static string GetRecipientHeading(TransactionalDocumentKind kind, bool isRtl) =>
        kind switch
        {
            TransactionalDocumentKind.Payslip => isRtl ? "الموظف" : "Employee",
            TransactionalDocumentKind.Certificate => isRtl ? "المُستفيد" : "Recipient",
            TransactionalDocumentKind.PaymentReceipt => isRtl ? "المستلم منه" : "Received From",
            _ => isRtl ? "إلى" : "Bill To",
        };

    private static string FormatMoney(decimal amount, string currencyCode) =>
        string.IsNullOrWhiteSpace(currencyCode)
            ? amount.ToString("N2", CultureInfo.InvariantCulture)
            : $"{amount.ToString("N2", CultureInfo.InvariantCulture)} {currencyCode.Trim().ToUpperInvariant()}";
}
