using Core.Application.Documents;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Core.Infrastructure.Documents;

public sealed partial class QuestPdfDocumentRenderer
{
    private static void BuildExecutiveHeader(
        IContainer container,
        ReportDocumentModel model,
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

                        if (!string.IsNullOrWhiteSpace(model.CategoryBadge))
                        {
                            row.AutoItem()
                                .AlignMiddle()
                                .Background(Color.FromHex(palette.AccentHex))
                                .PaddingHorizontal(8)
                                .PaddingVertical(3)
                                .Text(model.CategoryBadge)
                                .Bold()
                                .FontSize(7.5f)
                                .FontColor(Color.FromHex(palette.AccentInkHex));
                        }
                    });

                col.Item().Height(3).Background(Color.FromHex(palette.AccentHex));

                col.Item()
                    .Background(Color.FromHex(NexusDocumentPalette.LightGroundHex))
                    .BorderBottom(0.75f)
                    .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                    .PaddingHorizontal(12)
                    .PaddingVertical(9)
                    .Row(row =>
                    {
                        row.RelativeItem()
                            .Column(meta =>
                            {
                                meta.Item()
                                    .Text(model.Title)
                                    .Bold()
                                    .FontSize(14)
                                    .FontColor(Color.FromHex(NexusDocumentPalette.TextPrimaryHex));
                                if (!string.IsNullOrWhiteSpace(model.Subtitle))
                                {
                                    meta.Item()
                                        .PaddingTop(2)
                                        .Text(model.Subtitle)
                                        .FontSize(8.5f)
                                        .FontColor(
                                            Color.FromHex(NexusDocumentPalette.TextMutedHex)
                                        );
                                }
                            });

                        row.AutoItem()
                            .AlignMiddle()
                            .Column(right =>
                            {
                                if (!string.IsNullOrWhiteSpace(model.ScopeBadgeLabel))
                                {
                                    right
                                        .Item()
                                        .Border(0.75f)
                                        .BorderColor(Color.FromHex(palette.LightAccentTextHex))
                                        .Background(
                                            Color.FromHex(NexusDocumentPalette.SurfaceWhiteHex)
                                        )
                                        .PaddingHorizontal(6)
                                        .PaddingVertical(2)
                                        .Text(model.ScopeBadgeLabel)
                                        .Bold()
                                        .FontSize(7.5f)
                                        .FontColor(Color.FromHex(palette.LightAccentTextHex));
                                }

                                if (model.PeriodFromUtc.HasValue || model.PeriodToUtc.HasValue)
                                {
                                    var fromStr = model.PeriodFromUtc?.ToString("yyyy-MM-dd")
                                        ?? "—";
                                    var toStr = model.PeriodToUtc?.ToString("yyyy-MM-dd") ?? "—";
                                    right
                                        .Item()
                                        .PaddingTop(3)
                                        .Text($"{fromStr} → {toStr}")
                                        .FontSize(7.5f)
                                        .FontColor(
                                            Color.FromHex(NexusDocumentPalette.TextMutedHex)
                                        );
                                }
                            });
                    });
            });
    }

    private static void BuildOperationalHeader(
        IContainer container,
        ReportDocumentModel model,
        ResolvedDocumentPalette palette
    )
    {
        container
            .PaddingBottom(8)
            .Column(col =>
            {
                col.Item()
                    .Background(Color.FromHex(palette.PrimaryHex))
                    .PaddingHorizontal(10)
                    .PaddingVertical(7)
                    .Row(row =>
                    {
                        BuildBrandMark(row, palette);
                        row.AutoItem()
                            .AlignMiddle()
                            .Text(model.Title)
                            .Bold()
                            .FontSize(10.5f)
                            .FontColor(Color.FromHex(palette.PrimaryInkHex));
                    });

                col.Item().Height(2).Background(Color.FromHex(palette.AccentHex));

                if (
                    !string.IsNullOrWhiteSpace(model.ScopeBadgeLabel)
                    || !string.IsNullOrWhiteSpace(model.Subtitle)
                )
                {
                    col.Item()
                        .Background(Color.FromHex(NexusDocumentPalette.LightGroundHex))
                        .BorderBottom(0.5f)
                        .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                        .PaddingHorizontal(10)
                        .PaddingVertical(4)
                        .Row(row =>
                        {
                            row.RelativeItem()
                                .Text(model.Subtitle ?? string.Empty)
                                .FontSize(8)
                                .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));

                            if (!string.IsNullOrWhiteSpace(model.ScopeBadgeLabel))
                            {
                                row.AutoItem()
                                    .Text(model.ScopeBadgeLabel)
                                    .Bold()
                                    .FontSize(7.5f)
                                    .FontColor(Color.FromHex(palette.LightAccentTextHex));
                            }
                        });
                }
            });
    }

    private static void BuildExecutiveBody(
        IContainer container,
        ReportDocumentModel model,
        ResolvedDocumentPalette palette
    )
    {
        container.Column(col =>
        {
            col.Spacing(10);

            if (model.AppliedFilters is { Count: > 0 })
            {
                col.Item().Element(c => BuildAppliedFiltersStrip(c, model.AppliedFilters, palette));
            }

            if (model.KpiCards is { Count: > 0 })
            {
                col.Item().Element(c => BuildKpiRow(c, model.KpiCards, palette));
            }

            if (model.Charts is { Count: > 0 })
            {
                foreach (var chart in model.Charts)
                {
                    var png = SkiaChartRenderer.RenderChart(
                        chart,
                        palette.IsRtl,
                        width: 680,
                        height: 250,
                        primaryAccentHex: palette.LightAccentTextHex
                    );
                    if (png.Length > 0)
                    {
                        col.Item()
                            .ShowEntire()
                            .Border(0.75f)
                            .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                            .Background(Color.FromHex(NexusDocumentPalette.SurfaceWhiteHex))
                            .Padding(6)
                            .Image(png)
                            .FitWidth();
                    }
                }
            }

            if (model.Sections is { Count: > 0 })
            {
                foreach (var section in model.Sections)
                {
                    col.Item().Element(c => BuildReportTableSection(c, section, palette));
                }
            }

            if (model.Footnotes is { Count: > 0 })
            {
                col.Item().Element(c => BuildFootnotesBlock(c, model.Footnotes));
            }
        });
    }

    private static void BuildOperationalBody(
        IContainer container,
        ReportDocumentModel model,
        ResolvedDocumentPalette palette
    )
    {
        container.Column(col =>
        {
            col.Spacing(8);

            if (model.KpiCards is { Count: > 0 })
            {
                col.Item().Element(c => BuildKpiRow(c, model.KpiCards, palette));
            }

            if (model.Sections is { Count: > 0 })
            {
                foreach (var section in model.Sections)
                {
                    col.Item().Element(c => BuildReportTableSection(c, section, palette));
                }
            }

            if (model.Footnotes is { Count: > 0 })
            {
                col.Item().Element(c => BuildFootnotesBlock(c, model.Footnotes));
            }
        });
    }

    private static void BuildAppliedFiltersStrip(
        IContainer container,
        IReadOnlyList<KeyValuePair<string, string>> filters,
        ResolvedDocumentPalette palette
    )
    {
        container
            .Background(Color.FromHex(NexusDocumentPalette.SurfaceSubtleHex))
            .PaddingHorizontal(8)
            .PaddingVertical(5)
            .Text(text =>
            {
                text.Span(palette.IsRtl ? "الفلاتر المطبقة: " : "Filters: ")
                    .Bold()
                    .FontSize(7.5f)
                    .FontColor(Color.FromHex(NexusDocumentPalette.TextPrimaryHex));

                for (var i = 0; i < filters.Count; i++)
                {
                    if (i > 0)
                    {
                        text.Span("  |  ")
                            .FontSize(7.5f)
                            .FontColor(Color.FromHex(NexusDocumentPalette.HairlineHex));
                    }

                    text.Span($"{filters[i].Key}: ")
                        .Bold()
                        .FontSize(7.5f)
                        .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                    text.Span(filters[i].Value)
                        .FontSize(7.5f)
                        .FontColor(Color.FromHex(NexusDocumentPalette.TextPrimaryHex));
                }
            });
    }

    private static void BuildKpiRow(
        IContainer container,
        IReadOnlyList<ReportKpiCard> cards,
        ResolvedDocumentPalette palette
    )
    {
        container.Row(row =>
        {
            row.Spacing(6);
            foreach (var card in cards.Take(6))
            {
                var valueColor = card.IsAlert
                    ? NexusDocumentPalette.DestructiveHex
                    : DocumentColorHelper.EnsureReadableOnLight(
                        card.AccentHex,
                        NexusDocumentPalette.LightGroundHex,
                        palette.LightAccentTextHex
                    );

                row.RelativeItem()
                    .Border(0.75f)
                    .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                    .Background(Color.FromHex(NexusDocumentPalette.LightGroundHex))
                    .Padding(8)
                    .Column(inner =>
                    {
                        inner
                            .Item()
                            .Text(card.Label)
                            .FontSize(7.5f)
                            .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));

                        inner
                            .Item()
                            .PaddingTop(3)
                            .Text(card.Value)
                            .Bold()
                            .FontSize(14)
                            .FontColor(Color.FromHex(valueColor));

                        if (!string.IsNullOrWhiteSpace(card.DeltaText))
                        {
                            var deltaColor = card.IsAlert
                                ? NexusDocumentPalette.DestructiveHex
                                : (
                                    card.IsPositiveTrend
                                        ? NexusDocumentPalette.SuccessHex
                                        : NexusDocumentPalette.WarningHex
                                );

                            inner
                                .Item()
                                .PaddingTop(2)
                                .Text(card.DeltaText)
                                .FontSize(7)
                                .FontColor(Color.FromHex(deltaColor));
                        }
                    });
            }
        });
    }

    private static void BuildReportTableSection(
        IContainer container,
        ReportTableSection section,
        ResolvedDocumentPalette palette
    )
    {
        container.Column(col =>
        {
            col.Spacing(4);

            col.Item()
                .Row(row =>
                {
                    row.RelativeItem()
                        .Text(section.Title)
                        .Bold()
                        .FontSize(10.5f)
                        .FontColor(Color.FromHex(NexusDocumentPalette.TextPrimaryHex));

                    row.AutoItem()
                        .Text(
                            palette.IsRtl
                                ? $"{section.Rows.Count:N0} سجل"
                                : $"{section.Rows.Count:N0} rows"
                        )
                        .FontSize(7.5f)
                        .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                });

            if (!string.IsNullOrWhiteSpace(section.Subtitle))
            {
                col.Item()
                    .Text(section.Subtitle)
                    .FontSize(8)
                    .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
            }

            if (section.Rows.Count == 0 || section.Columns.Count == 0)
            {
                col.Item()
                    .Border(0.75f)
                    .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                    .Background(Color.FromHex(NexusDocumentPalette.LightGroundHex))
                    .Padding(10)
                    .Text(
                        section.EmptyMessage
                            ?? (
                                palette.IsRtl
                                    ? "لا توجد بيانات مطابقة."
                                    : "No matching records found."
                            )
                    )
                    .FontSize(8.5f)
                    .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                return;
            }

            var cappedRows = section.Rows.Take(Math.Max(1, section.MaxPdfRows)).ToList();

            col.Item()
                .Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        foreach (var colSpec in section.Columns)
                        {
                            columns.RelativeColumn(Math.Max(0.5f, colSpec.RelativeWidth));
                        }
                    });

                    table.Header(header =>
                    {
                        foreach (var colSpec in section.Columns)
                        {
                            var label =
                                palette.IsRtl && !string.IsNullOrWhiteSpace(colSpec.HeaderAr)
                                    ? colSpec.HeaderAr
                                    : colSpec.HeaderEn;

                            var cell = header
                                .Cell()
                                .Background(Color.FromHex(palette.PrimaryHex))
                                .PaddingHorizontal(5)
                                .PaddingVertical(5);

                            if (colSpec.AlignRight && !palette.IsRtl)
                            {
                                cell = cell.AlignRight();
                            }

                            cell.Text(label)
                                .Bold()
                                .FontSize(7.5f)
                                .FontColor(Color.FromHex(palette.PrimaryInkHex));
                        }
                    });

                    for (var r = 0; r < cappedRows.Count; r++)
                    {
                        var rowDict = cappedRows[r];
                        var rowBg =
                            r % 2 == 0
                                ? NexusDocumentPalette.SurfaceWhiteHex
                                : NexusDocumentPalette.LightGroundHex;

                        foreach (var colSpec in section.Columns)
                        {
                            rowDict.TryGetValue(colSpec.Key, out var val);
                            var cell = table
                                .Cell()
                                .Background(Color.FromHex(rowBg))
                                .BorderBottom(0.5f)
                                .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
                                .PaddingHorizontal(5)
                                .PaddingVertical(4);

                            if (colSpec.AlignRight && !palette.IsRtl)
                            {
                                cell = cell.AlignRight();
                            }

                            var textSpan = cell.Text(val ?? "—").FontSize(7.8f);
                            if (colSpec.IsBold)
                            {
                                textSpan.Bold();
                            }
                        }
                    }

                    if (section.IncludeSummaryRow && section.SummaryRow is not null)
                    {
                        foreach (var colSpec in section.Columns)
                        {
                            section.SummaryRow.TryGetValue(colSpec.Key, out var sumVal);
                            var cell = table
                                .Cell()
                                .Background(Color.FromHex(NexusDocumentPalette.SurfaceSubtleHex))
                                .BorderTop(1f)
                                .BorderColor(Color.FromHex(palette.PrimaryHex))
                                .PaddingHorizontal(5)
                                .PaddingVertical(5);

                            if (colSpec.AlignRight && !palette.IsRtl)
                            {
                                cell = cell.AlignRight();
                            }

                            cell.Text(sumVal ?? string.Empty)
                                .Bold()
                                .FontSize(8f)
                                .FontColor(Color.FromHex(NexusDocumentPalette.TextPrimaryHex));
                        }
                    }
                });

            if (section.Rows.Count > cappedRows.Count)
            {
                col.Item()
                    .PaddingTop(2)
                    .Text(
                        palette.IsRtl
                            ? $"يتم عرض أول {cappedRows.Count:N0} من {section.Rows.Count:N0} سجل في ملف PDF. استخدم XLSX أو CSV للحصول على البيانات الكاملة."
                            : $"Showing first {cappedRows.Count:N0} of {section.Rows.Count:N0} rows in PDF. Export XLSX or CSV for the complete dataset."
                    )
                    .Italic()
                    .FontSize(7.5f)
                    .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
            }
        });
    }

    private static void BuildFootnotesBlock(IContainer container, IReadOnlyList<string> footnotes)
    {
        container
            .BorderTop(0.5f)
            .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
            .PaddingTop(6)
            .Column(col =>
            {
                col.Spacing(2);
                foreach (var note in footnotes)
                {
                    col.Item()
                        .Text($"• {note}")
                        .FontSize(7.5f)
                        .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                }
            });
    }
}
