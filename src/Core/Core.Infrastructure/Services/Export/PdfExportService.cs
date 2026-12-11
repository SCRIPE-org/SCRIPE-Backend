using Core.Application.DTOs;
using Core.Infrastructure.Documents;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Core.Infrastructure.Services.Export;

/// <summary>
/// Generates professional PDF audit reports using QuestPDF.
/// Pages: Cover → Executive Dashboard (charts) → Data Table → Security Summary.
/// All table cells are inlined to avoid QuestPDF internal type mismatches.
/// </summary>
public sealed class PdfExportService
{
    static PdfExportService()
    {
        DocumentFontRegistry.EnsureInitialized();
    }

    public Task<byte[]> GeneratePdfReportAsync(AuditExportData data, CancellationToken ct = default)
    {
        var document = Document.Create(container =>
        {
            // Page 1: Cover
            container.Page(page =>
            {
                ConfigurePage(page);
                page.Content().Column(col => BuildCoverPage(col, data));
            });

            // Page 2: Executive Dashboard (Charts)
            container.Page(page =>
            {
                ConfigurePage(page);
                page.Header().Element(e => BuildHeader(e, "Executive Dashboard"));
                page.Content().Column(col => BuildDashboardPage(col, data));
                page.Footer().Element(BuildFooter);
            });

            // Page 3: Data Table
            container.Page(page =>
            {
                ConfigurePage(page);
                page.Header().Element(e => BuildHeader(e, "Audit Log Data"));
                page.Content().Column(col => BuildDataTable(col, data));
                page.Footer().Element(BuildFooter);
            });

            // Page 4: Security Analysis
            container.Page(page =>
            {
                ConfigurePage(page);
                page.Header().Element(e => BuildHeader(e, "Security Analysis"));
                page.Content().Column(col => BuildSecurityPage(col, data));
                page.Footer().Element(BuildFooter);
            });
        });

        return Task.FromResult(document.GeneratePdf());
    }

    // ────────────────────────────────────────────────────────────────
    //  Common Page Setup
    // ────────────────────────────────────────────────────────────────

    private static void ConfigurePage(PageDescriptor page)
    {
        page.Size(PageSizes.A4);
        page.Margin(30);
        page.DefaultTextStyle(x =>
            x.FontSize(9).FontFamily(DocumentFontRegistry.DefaultPdfFontFamilies)
        );
    }

    private static void BuildHeader(IContainer container, string title)
    {
        container
            .BorderBottom(1)
            .BorderColor(Colors.Blue.Darken2)
            .Padding(5)
            .Row(row =>
            {
                row.RelativeItem().Text(title).Bold().FontSize(12).FontColor(Colors.Blue.Darken2);
                row.ConstantItem(120)
                    .AlignRight()
                    .Text("Audit Trail Report")
                    .FontSize(8)
                    .FontColor(Colors.Grey.Medium);
            });
    }

    private static void BuildFooter(IContainer container)
    {
        container
            .BorderTop(1)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(5)
            .Row(row =>
            {
                row.RelativeItem()
                    .Text(t =>
                    {
                        t.Span("Generated: ").FontSize(7).FontColor(Colors.Grey.Medium);
                        t.Span(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm UTC"))
                            .FontSize(7)
                            .FontColor(Colors.Grey.Medium);
                    });
                row.ConstantItem(80)
                    .AlignRight()
                    .Text(t =>
                    {
                        t.Span("Page ").FontSize(7);
                        t.CurrentPageNumber().FontSize(7);
                        t.Span(" of ").FontSize(7);
                        t.TotalPages().FontSize(7);
                    });
            });
    }

    // ────────────────────────────────────────────────────────────────
    //  Page 1: Cover
    // ────────────────────────────────────────────────────────────────

    private static void BuildCoverPage(ColumnDescriptor col, AuditExportData data)
    {
        col.Item()
            .PaddingTop(120)
            .AlignCenter()
            .Column(inner =>
            {
                inner
                    .Item()
                    .AlignCenter()
                    .Text("AUDIT TRAIL REPORT")
                    .Bold()
                    .FontSize(32)
                    .FontColor(Colors.Blue.Darken2);

                inner
                    .Item()
                    .PaddingTop(8)
                    .AlignCenter()
                    .Text("Comprehensive Security & Activity Analysis")
                    .FontSize(14)
                    .FontColor(Colors.Grey.Darken1);

                inner
                    .Item()
                    .PaddingTop(40)
                    .AlignCenter()
                    .Width(200)
                    .LineHorizontal(2)
                    .LineColor(Colors.Blue.Darken2);

                inner
                    .Item()
                    .PaddingTop(30)
                    .AlignCenter()
                    .Text(t =>
                    {
                        t.Span("Date Range: ").Bold().FontSize(11);
                        var from = data.FilterDateFrom?.ToString("yyyy-MM-dd") ?? "All Time";
                        var to = data.FilterDateTo?.ToString("yyyy-MM-dd") ?? "Present";
                        t.Span($"{from} — {to}").FontSize(11);
                    });

                if (!string.IsNullOrWhiteSpace(data.TenantName))
                    inner
                        .Item()
                        .PaddingTop(6)
                        .AlignCenter()
                        .Text(t =>
                        {
                            t.Span("Tenant: ").Bold().FontSize(11);
                            t.Span(data.TenantName).FontSize(11);
                        });

                inner
                    .Item()
                    .PaddingTop(6)
                    .AlignCenter()
                    .Text(t =>
                    {
                        t.Span("Generated: ").Bold().FontSize(11);
                        t.Span(data.GeneratedAt.ToString("yyyy-MM-dd HH:mm:ss UTC")).FontSize(11);
                    });

                inner
                    .Item()
                    .PaddingTop(6)
                    .AlignCenter()
                    .Text(t =>
                    {
                        t.Span("By: ").Bold().FontSize(11);
                        t.Span(data.GeneratedBy ?? "System").FontSize(11);
                    });

                // Filters summary
                if (
                    !string.IsNullOrWhiteSpace(data.FilterEventType)
                    || !string.IsNullOrWhiteSpace(data.FilterUsername)
                    || !string.IsNullOrWhiteSpace(data.FilterEntityType)
                )
                {
                    inner
                        .Item()
                        .PaddingTop(30)
                        .AlignCenter()
                        .Text("Applied Filters")
                        .Bold()
                        .FontSize(12)
                        .FontColor(Colors.Grey.Darken1);

                    if (!string.IsNullOrWhiteSpace(data.FilterEventType))
                        inner
                            .Item()
                            .PaddingTop(4)
                            .AlignCenter()
                            .Text($"Event Type: {data.FilterEventType}")
                            .FontSize(10);
                    if (!string.IsNullOrWhiteSpace(data.FilterUsername))
                        inner
                            .Item()
                            .PaddingTop(4)
                            .AlignCenter()
                            .Text($"Username: {data.FilterUsername}")
                            .FontSize(10);
                    if (!string.IsNullOrWhiteSpace(data.FilterEntityType))
                        inner
                            .Item()
                            .PaddingTop(4)
                            .AlignCenter()
                            .Text($"Entity Type: {data.FilterEntityType}")
                            .FontSize(10);
                }
            });

        // Summary box at bottom
        col.Item()
            .PaddingTop(60)
            .AlignCenter()
            .Width(350)
            .Border(1)
            .BorderColor(Colors.Blue.Lighten2)
            .Background(Colors.Blue.Lighten5)
            .Padding(15)
            .Row(row =>
            {
                row.RelativeItem()
                    .Column(c =>
                    {
                        c.Item()
                            .AlignCenter()
                            .Text(data.TotalEvents.ToString("N0"))
                            .Bold()
                            .FontSize(24)
                            .FontColor(Colors.Blue.Darken2);
                        c.Item().AlignCenter().Text("Total Events").FontSize(10);
                    });
                row.RelativeItem()
                    .Column(c =>
                    {
                        c.Item()
                            .AlignCenter()
                            .Text($"{data.SuccessRate}%")
                            .Bold()
                            .FontSize(24)
                            .FontColor(Colors.Green.Darken1);
                        c.Item().AlignCenter().Text("Success Rate").FontSize(10);
                    });
                row.RelativeItem()
                    .Column(c =>
                    {
                        c.Item()
                            .AlignCenter()
                            .Text(data.UniqueUsers.ToString("N0"))
                            .Bold()
                            .FontSize(24)
                            .FontColor(Colors.DeepPurple.Darken1);
                        c.Item().AlignCenter().Text("Unique Users").FontSize(10);
                    });
            });
    }

    // ────────────────────────────────────────────────────────────────
    //  Page 2: Dashboard (Charts + KPIs)
    // ────────────────────────────────────────────────────────────────

    private static void BuildDashboardPage(ColumnDescriptor col, AuditExportData data)
    {
        // KPI Row
        col.Item()
            .PaddingBottom(10)
            .Row(row =>
            {
                BuildKpiCard(
                    row,
                    "Total Events",
                    data.TotalEvents.ToString("N0"),
                    Colors.Blue.Darken1
                );
                BuildKpiCard(row, "Success Rate", $"{data.SuccessRate}%", Colors.Green.Darken1);
                BuildKpiCard(row, "Failures", data.FailureCount.ToString("N0"), Colors.Red.Darken1);
                BuildKpiCard(
                    row,
                    "Unique IPs",
                    data.UniqueIPs.ToString("N0"),
                    Colors.Orange.Darken1
                );
            });

        // Event Distribution Pie Chart
        if (data.EventDistribution.Count > 0)
        {
            col.Item()
                .PaddingBottom(10)
                .Border(1)
                .BorderColor(Colors.Grey.Lighten2)
                .Padding(10)
                .Column(inner =>
                {
                    inner
                        .Item()
                        .PaddingBottom(5)
                        .Text("Event Type Distribution")
                        .Bold()
                        .FontSize(11);

                    var chartData = data
                        .EventDistribution.Take(10)
                        .Select(e => (e.EventType, (double)e.Count))
                        .ToList();
                    var chartBytes = ChartRenderer.RenderPieChart(chartData, 500, 300);
                    if (chartBytes.Length > 0)
                        inner.Item().AlignCenter().Width(400).Image(chartBytes);
                });
        }

        // Daily Activity Line Chart
        if (data.DailyActivity.Count >= 2)
        {
            col.Item()
                .PaddingBottom(10)
                .Border(1)
                .BorderColor(Colors.Grey.Lighten2)
                .Padding(10)
                .Column(inner =>
                {
                    inner.Item().PaddingBottom(5).Text("Daily Activity Trend").Bold().FontSize(11);

                    var lineData = data
                        .DailyActivity.Select(d => (d.Date, (double)d.Success, (double)d.Failure))
                        .ToList();
                    var chartBytes = ChartRenderer.RenderLineChart(lineData, 500, 250);
                    if (chartBytes.Length > 0)
                        inner.Item().AlignCenter().Width(420).Image(chartBytes);
                });
        }

        // Top Users Bar Chart
        if (data.TopUsers.Count > 0)
        {
            col.Item()
                .PaddingBottom(10)
                .Border(1)
                .BorderColor(Colors.Grey.Lighten2)
                .Padding(10)
                .Column(inner =>
                {
                    inner.Item().PaddingBottom(5).Text("Top Users by Activity").Bold().FontSize(11);

                    var barData = data
                        .TopUsers.Take(8)
                        .Select(u => (u.Username, (double)u.EventCount))
                        .ToList();
                    var chartBytes = ChartRenderer.RenderBarChart(barData, 500, 250, "");
                    if (chartBytes.Length > 0)
                        inner.Item().AlignCenter().Width(420).Image(chartBytes);
                });
        }
    }

    private static void BuildKpiCard(RowDescriptor row, string label, string value, Color color)
    {
        row.RelativeItem()
            .Padding(3)
            .Border(1)
            .BorderColor(Colors.Grey.Lighten2)
            .Background(Colors.White)
            .Padding(8)
            .Column(col =>
            {
                col.Item().AlignCenter().Text(value).Bold().FontSize(18).FontColor(color);
                col.Item().AlignCenter().Text(label).FontSize(8).FontColor(Colors.Grey.Darken1);
            });
    }

    // ────────────────────────────────────────────────────────────────
    //  Page 3: Data Table
    // ────────────────────────────────────────────────────────────────

    private static void BuildDataTable(ColumnDescriptor col, AuditExportData data)
    {
        col.Item()
            .PaddingBottom(5)
            .Text($"Showing {data.Rows.Count:N0} of {data.TotalEvents:N0} events")
            .FontSize(9)
            .FontColor(Colors.Grey.Darken1);

        col.Item()
            .Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(70); // Timestamp
                    columns.RelativeColumn(2); // Event Type
                    columns.ConstantColumn(30); // Method
                    columns.RelativeColumn(3); // Endpoint
                    columns.RelativeColumn(1.5f); // Entity
                    columns.RelativeColumn(1.5f); // Username
                    columns.ConstantColumn(50); // Status
                });

                // ── Header (all inlined to avoid type mismatch) ──
                table.Header(header =>
                {
                    header
                        .Cell()
                        .Background(Colors.Blue.Darken2)
                        .Padding(4)
                        .Text("Timestamp")
                        .FontSize(7)
                        .Bold()
                        .FontColor(Colors.White);
                    header
                        .Cell()
                        .Background(Colors.Blue.Darken2)
                        .Padding(4)
                        .Text("Event")
                        .FontSize(7)
                        .Bold()
                        .FontColor(Colors.White);
                    header
                        .Cell()
                        .Background(Colors.Blue.Darken2)
                        .Padding(4)
                        .Text("Meth")
                        .FontSize(7)
                        .Bold()
                        .FontColor(Colors.White);
                    header
                        .Cell()
                        .Background(Colors.Blue.Darken2)
                        .Padding(4)
                        .Text("Endpoint")
                        .FontSize(7)
                        .Bold()
                        .FontColor(Colors.White);
                    header
                        .Cell()
                        .Background(Colors.Blue.Darken2)
                        .Padding(4)
                        .Text("Entity")
                        .FontSize(7)
                        .Bold()
                        .FontColor(Colors.White);
                    header
                        .Cell()
                        .Background(Colors.Blue.Darken2)
                        .Padding(4)
                        .Text("User")
                        .FontSize(7)
                        .Bold()
                        .FontColor(Colors.White);
                    header
                        .Cell()
                        .Background(Colors.Blue.Darken2)
                        .Padding(4)
                        .Text("Status")
                        .FontSize(7)
                        .Bold()
                        .FontColor(Colors.White);
                });

                // ── Data rows ──
                var rowIndex = 0;
                foreach (var r in data.Rows.Take(500)) // PDF caps at 500 rows
                {
                    var bg = rowIndex % 2 == 0 ? Colors.White : Colors.Grey.Lighten4;
                    if (!r.IsSuccess)
                        bg = Color.FromHex("#FEE2E2");

                    table
                        .Cell()
                        .Background(bg)
                        .BorderBottom(0.5f)
                        .BorderColor(Colors.Grey.Lighten2)
                        .Padding(3)
                        .Text(r.Timestamp.ToString("MM/dd HH:mm"))
                        .FontSize(7);
                    table
                        .Cell()
                        .Background(bg)
                        .BorderBottom(0.5f)
                        .BorderColor(Colors.Grey.Lighten2)
                        .Padding(3)
                        .Text(r.EventType)
                        .FontSize(7);
                    table
                        .Cell()
                        .Background(bg)
                        .BorderBottom(0.5f)
                        .BorderColor(Colors.Grey.Lighten2)
                        .Padding(3)
                        .Text(r.HttpMethod ?? "")
                        .FontSize(7);
                    table
                        .Cell()
                        .Background(bg)
                        .BorderBottom(0.5f)
                        .BorderColor(Colors.Grey.Lighten2)
                        .Padding(3)
                        .Text(Truncate(r.Endpoint, 40))
                        .FontSize(7);
                    table
                        .Cell()
                        .Background(bg)
                        .BorderBottom(0.5f)
                        .BorderColor(Colors.Grey.Lighten2)
                        .Padding(3)
                        .Text(r.EntityType ?? "")
                        .FontSize(7);
                    table
                        .Cell()
                        .Background(bg)
                        .BorderBottom(0.5f)
                        .BorderColor(Colors.Grey.Lighten2)
                        .Padding(3)
                        .Text(r.Username ?? "")
                        .FontSize(7);
                    table
                        .Cell()
                        .Background(bg)
                        .BorderBottom(0.5f)
                        .BorderColor(Colors.Grey.Lighten2)
                        .Padding(3)
                        .Text(r.IsSuccess ? "✓" : "✗")
                        .FontSize(8)
                        .FontColor(r.IsSuccess ? Colors.Green.Darken1 : Colors.Red.Darken1);

                    rowIndex++;
                }
            });

        if (data.Rows.Count > 500)
            col.Item()
                .PaddingTop(5)
                .Text(
                    $"⚠ Showing first 500 of {data.Rows.Count:N0} rows. Use Excel or CSV for complete data."
                )
                .FontSize(8)
                .FontColor(Colors.Orange.Darken2)
                .Italic();
    }

    // ────────────────────────────────────────────────────────────────
    //  Page 4: Security Analysis
    // ────────────────────────────────────────────────────────────────

    private static void BuildSecurityPage(ColumnDescriptor col, AuditExportData data)
    {
        // Security Events Summary
        col.Item()
            .PaddingBottom(10)
            .Border(1)
            .BorderColor(Colors.Red.Lighten2)
            .Background(Color.FromHex("#FEF2F2"))
            .Padding(10)
            .Column(inner =>
            {
                inner
                    .Item()
                    .PaddingBottom(5)
                    .Text("Security Events Summary")
                    .Bold()
                    .FontSize(12)
                    .FontColor(Colors.Red.Darken2);

                if (data.SecurityEvents.Count == 0)
                {
                    inner
                        .Item()
                        .Text("No security incidents detected in this period.")
                        .FontSize(10)
                        .FontColor(Colors.Green.Darken1);
                    return;
                }

                inner
                    .Item()
                    .Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.ConstantColumn(60);
                            columns.RelativeColumn(2);
                        });

                        table.Header(header =>
                        {
                            header
                                .Cell()
                                .Background(Colors.Red.Darken1)
                                .Padding(4)
                                .Text("Event Type")
                                .FontSize(8)
                                .Bold()
                                .FontColor(Colors.White);
                            header
                                .Cell()
                                .Background(Colors.Red.Darken1)
                                .Padding(4)
                                .Text("Count")
                                .FontSize(8)
                                .Bold()
                                .FontColor(Colors.White);
                            header
                                .Cell()
                                .Background(Colors.Red.Darken1)
                                .Padding(4)
                                .Text("Last Occurrence")
                                .FontSize(8)
                                .Bold()
                                .FontColor(Colors.White);
                        });

                        foreach (var evt in data.SecurityEvents)
                        {
                            var bg = evt.Count > 10 ? Color.FromHex("#FECACA") : Colors.White;
                            table.Cell().Background(bg).Padding(3).Text(evt.EventType).FontSize(8);
                            table
                                .Cell()
                                .Background(bg)
                                .Padding(3)
                                .Text(evt.Count.ToString())
                                .FontSize(8)
                                .FontColor(evt.Count > 10 ? Colors.Red.Darken2 : Colors.Black);
                            table
                                .Cell()
                                .Background(bg)
                                .Padding(3)
                                .Text(evt.LastOccurrence?.ToString("yyyy-MM-dd HH:mm") ?? "N/A")
                                .FontSize(8);
                        }
                    });
            });

        // Top IPs
        col.Item()
            .PaddingBottom(10)
            .Border(1)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(10)
            .Column(inner =>
            {
                inner.Item().PaddingBottom(5).Text("Top IP Addresses").Bold().FontSize(12);

                if (data.TopIPs.Count == 0)
                {
                    inner.Item().Text("No IP data available.").FontSize(10);
                    return;
                }

                // Bar chart of IPs
                var ipChartData = data
                    .TopIPs.Take(8)
                    .Select(ip => (ip.IpAddress, (double)ip.EventCount))
                    .ToList();
                var chartBytes = ChartRenderer.RenderBarChart(
                    ipChartData,
                    500,
                    220,
                    "Events per IP"
                );
                if (chartBytes.Length > 0)
                    inner.Item().AlignCenter().Width(420).Image(chartBytes);

                inner
                    .Item()
                    .PaddingTop(8)
                    .Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(2);
                            columns.ConstantColumn(60);
                            columns.ConstantColumn(60);
                            columns.RelativeColumn(2);
                        });

                        table.Header(header =>
                        {
                            header
                                .Cell()
                                .Background(Colors.Grey.Darken2)
                                .Padding(4)
                                .Text("IP Address")
                                .FontSize(8)
                                .Bold()
                                .FontColor(Colors.White);
                            header
                                .Cell()
                                .Background(Colors.Grey.Darken2)
                                .Padding(4)
                                .Text("Events")
                                .FontSize(8)
                                .Bold()
                                .FontColor(Colors.White);
                            header
                                .Cell()
                                .Background(Colors.Grey.Darken2)
                                .Padding(4)
                                .Text("Failures")
                                .FontSize(8)
                                .Bold()
                                .FontColor(Colors.White);
                            header
                                .Cell()
                                .Background(Colors.Grey.Darken2)
                                .Padding(4)
                                .Text("Last User")
                                .FontSize(8)
                                .Bold()
                                .FontColor(Colors.White);
                        });

                        foreach (var ip in data.TopIPs)
                        {
                            var bg = ip.FailureCount > 5 ? Color.FromHex("#FEE2E2") : Colors.White;
                            table.Cell().Background(bg).Padding(3).Text(ip.IpAddress).FontSize(8);
                            table
                                .Cell()
                                .Background(bg)
                                .Padding(3)
                                .Text(ip.EventCount.ToString())
                                .FontSize(8);
                            table
                                .Cell()
                                .Background(bg)
                                .Padding(3)
                                .Text(ip.FailureCount.ToString())
                                .FontSize(8)
                                .FontColor(ip.FailureCount > 5 ? Colors.Red.Darken1 : Colors.Black);
                            table
                                .Cell()
                                .Background(bg)
                                .Padding(3)
                                .Text(ip.LastUsername ?? "Unknown")
                                .FontSize(8);
                        }
                    });
            });
    }

    // ────────────────────────────────────────────────────────────────
    //  Page-Specific Overview PDF (Cover + KPI Dashboard only)
    // ────────────────────────────────────────────────────────────────

    public Task<byte[]> GenerateOverviewPdfAsync(
        AuditExportData data,
        CancellationToken ct = default
    )
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigurePage(page);
                page.Content().Column(col => BuildCoverPage(col, data));
            });

            container.Page(page =>
            {
                ConfigurePage(page);
                page.Header().Element(e => BuildHeader(e, "Overview Dashboard"));
                page.Content().Column(col => BuildDashboardPage(col, data));
                page.Footer().Element(BuildFooter);
            });
        });

        return Task.FromResult(document.GeneratePdf());
    }

    // ────────────────────────────────────────────────────────────────
    //  Page-Specific Analytics PDF (Cover + Dashboard + Data Table)
    // ────────────────────────────────────────────────────────────────

    public Task<byte[]> GenerateAnalyticsPdfAsync(
        AuditExportData data,
        CancellationToken ct = default
    )
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigurePage(page);
                page.Content().Column(col => BuildCoverPage(col, data));
            });

            container.Page(page =>
            {
                ConfigurePage(page);
                page.Header().Element(e => BuildHeader(e, "Analytics Dashboard"));
                page.Content().Column(col => BuildDashboardPage(col, data));
                page.Footer().Element(BuildFooter);
            });

            container.Page(page =>
            {
                ConfigurePage(page);
                page.Header().Element(e => BuildHeader(e, "Audit Log Data"));
                page.Content().Column(col => BuildDataTable(col, data));
                page.Footer().Element(BuildFooter);
            });
        });

        return Task.FromResult(document.GeneratePdf());
    }

    // ────────────────────────────────────────────────────────────────
    //  Page-Specific Security PDF (Cover + Security Analysis)
    // ────────────────────────────────────────────────────────────────

    public Task<byte[]> GenerateSecurityPdfAsync(
        AuditExportData data,
        CancellationToken ct = default
    )
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigurePage(page);
                page.Content().Column(col => BuildCoverPage(col, data));
            });

            container.Page(page =>
            {
                ConfigurePage(page);
                page.Header().Element(e => BuildHeader(e, "Security Analysis"));
                page.Content().Column(col => BuildSecurityPage(col, data));
                page.Footer().Element(BuildFooter);
            });
        });

        return Task.FromResult(document.GeneratePdf());
    }

    // ────────────────────────────────────────────────────────────────
    //  Helpers
    // ────────────────────────────────────────────────────────────────

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";
        return value.Length > maxLength ? value[..(maxLength - 3)] + "…" : value;
    }
}
