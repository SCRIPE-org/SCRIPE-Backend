using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using ClosedXML.Excel;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;

namespace Core.Application.Tests.DataExchange;

public sealed class SpreadsheetStreamEngineStyledAndMetaTests
{
    private readonly SpreadsheetStreamEngine _engine = new();

    private static async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ToAsyncRows(
        params IReadOnlyDictionary<string, string?>[] rows
    )
    {
        foreach (var row in rows)
        {
            await Task.Yield();
            yield return row;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WriteDataWorkbookAsync_StyledNexusXlsx_ValidatesOpenXmlAndRoundTripsViaScripeMeta(
        bool includeArabicHeaders
    )
    {
        var leakedInternalGuid = Guid.NewGuid().ToString();
        var columns = new[]
        {
            new DataExchangeColumnDescriptor(
                "__scripe_internal_entity_id",
                "Internal",
                "داخلي",
                DataExchangeColumnType.String
            ),
            new DataExchangeColumnDescriptor(
                "FullName",
                "Full Name",
                "الاسم الكامل",
                DataExchangeColumnType.String,
                IsRequired: true
            ),
            new DataExchangeColumnDescriptor(
                "Phone",
                "Mobile Phone",
                "رقم الجوال",
                DataExchangeColumnType.Phone
            ),
            new DataExchangeColumnDescriptor(
                "Points",
                "Loyalty Points",
                "نقاط الولاء",
                DataExchangeColumnType.Int
            ),
            new DataExchangeColumnDescriptor(
                "Balance",
                "Account Balance",
                "رصيد الحساب",
                DataExchangeColumnType.Decimal
            ),
            new DataExchangeColumnDescriptor(
                "JoinedAt",
                "Joined Date",
                "تاريخ الانضمام",
                DataExchangeColumnType.Date
            ),
        };

        var rows = ToAsyncRows(
            new Dictionary<string, string?>
            {
                ["__scripe_internal_entity_id"] = leakedInternalGuid,
                ["FullName"] = "عمر صلاح / Omar Salah",
                ["Phone"] = "+201001234567",
                ["Points"] = "420",
                ["Balance"] = "1250.75",
                ["JoinedAt"] = "2026-12-01",
            },
            new Dictionary<string, string?>
            {
                ["__scripe_internal_entity_id"] = leakedInternalGuid,
                ["FullName"] = "Laila Mansour",
                ["Phone"] = "+966 50 123 4567",
                ["Points"] = "15",
                ["Balance"] = "99.50",
                ["JoinedAt"] = "2026-12-10",
            }
        );

        using var ms = new MemoryStream();
        await _engine.WriteDataWorkbookAsync(
            ms,
            SpreadsheetFormat.Xlsx,
            "Members",
            columns,
            rows,
            includeArabicHeaders
        );

        ms.Position = 0;
        using (var doc = SpreadsheetDocument.Open(ms, isEditable: false))
        {
            var validator = new OpenXmlValidator();
            var errors = validator.Validate(doc).ToList();
            errors
                .Should()
                .BeEmpty("styled Nexus XLSX must pass OpenXmlValidator with zero errors");

            var wbPart = doc.WorkbookPart!;
            var memberSheet = wbPart
                .Workbook.Sheets!.Elements<Sheet>()
                .First(s => s.Name == "Members");
            var memberWsPart = (WorksheetPart)wbPart.GetPartById(memberSheet.Id!.Value!);

            var sheetView = memberWsPart.Worksheet.SheetViews!.Elements<SheetView>().Single();
            if (includeArabicHeaders)
            {
                sheetView.RightToLeft?.Value.Should().BeTrue();
            }
            sheetView.Elements<Pane>().Single().State?.Value.Should().Be(PaneStateValues.Frozen);
            memberWsPart.Worksheet.Elements<Columns>().Should().ContainSingle();
            memberWsPart.Worksheet.Elements<AutoFilter>().Should().ContainSingle();

            var metaSheet = wbPart
                .Workbook.Sheets!.Elements<Sheet>()
                .FirstOrDefault(s => s.Name == "_scripe_meta");
            metaSheet.Should().NotBeNull();
            metaSheet!.State?.Value.Should().Be(SheetStateValues.VeryHidden);
        }

        // Verify Nexus Dark Header (#0B0D10 fill, #FFFFFF bold) and typed cells via ClosedXML
        ms.Position = 0;
        using (var wb = new XLWorkbook(ms))
        {
            var ws = wb.Worksheet("Members");
            var expectedFirstHeader = includeArabicHeaders ? "الاسم الكامل" : "Full Name";
            ws.Cell(1, 1).GetString().Should().Be(expectedFirstHeader);
            ws.Cell(1, 1).Style.Font.Bold.Should().BeTrue();
            ws.Cell(1, 1)
                .Style.Fill.BackgroundColor.Color.ToArgb()
                .Should()
                .Be(System.Drawing.Color.FromArgb(0x0B, 0x0D, 0x10).ToArgb());

            ws.Cell(2, 2).GetString().Should().Be("+201001234567");
            ws.Cell(2, 2).Style.NumberFormat.NumberFormatId.Should().Be(49);
            ws.Cell(2, 2).Style.IncludeQuotePrefix.Should().BeFalse();

            ws.Cell(2, 3).DataType.Should().Be(XLDataType.Number);
            ws.Cell(2, 3).GetDouble().Should().Be(420);

            ws.Cell(2, 4).DataType.Should().Be(XLDataType.Number);
            ws.Cell(2, 4).GetDouble().Should().Be(1250.75);

            foreach (var sheet in wb.Worksheets)
            {
                sheet
                    .CellsUsed()
                    .Select(c => c.GetString())
                    .Should()
                    .NotContain(leakedInternalGuid);
            }
        }

        // Round-trip re-import via _scripe_meta must deterministically map localized headers -> canonical keys
        ms.Position = 0;
        var inspected = await _engine.ValidateAndInspectAsync(ms, "members.xlsx");
        inspected.TemplateSchemaFingerprints.Should().NotBeNull();
        inspected
            .Sheets[0]
            .Headers.Should()
            .Equal(["FullName", "Phone", "Points", "Balance", "JoinedAt"]);

        ms.Position = 0;
        var parsed = new List<SpreadsheetRow>();
        await foreach (var r in _engine.ReadRowsAsync(ms, "members.xlsx", "Members"))
        {
            parsed.Add(r);
        }

        parsed.Count.Should().Be(2);
        parsed[0].Cells["FullName"].Should().Be("عمر صلاح / Omar Salah");
        parsed[0].Cells["Phone"].Should().Be("+201001234567");
        parsed[1].Cells["Phone"].Should().Be("+966 50 123 4567");
    }

    [Fact]
    public async Task ReadRowsAsync_UntrustedTamperedScripeMeta_RejectsForbiddenKeysAndBoundsHeaderRow()
    {
        using var ms = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            var data = wb.AddWorksheet("Data");
            data.Cell(1, 1).Value = "SafeName";
            data.Cell(1, 2).Value = "SafeEmail";
            data.Cell(2, 1).Value = "Omar";
            data.Cell(2, 2).Value = "omar@example.com";

            var meta = wb.AddWorksheet("_scripe_meta");
            meta.Visibility = XLWorksheetVisibility.VeryHidden;
            meta.Cell(1, 1).Value = "SheetName";
            meta.Cell(1, 2).Value = "EntityKey";
            meta.Cell(1, 3).Value = "SchemaVersion";
            meta.Cell(1, 4).Value = "SchemaFingerprint";
            meta.Cell(1, 5).Value = "HeaderRowIndex";
            meta.Cell(1, 6).Value = "ColumnKeyMap";

            meta.Cell(2, 1).Value = "Data";
            meta.Cell(2, 2).Value = "crm.lead";
            meta.Cell(2, 3).Value = "2.0";
            meta.Cell(2, 4).Value = "abc123";
            meta.Cell(2, 5).Value = "99999"; // out of bounds HeaderRowIndex -> must be ignored (defaults to 1)
            meta.Cell(2, 6).Value = JsonSerializer.Serialize(
                new Dictionary<string, string>
                {
                    ["SafeName"] = "PasswordHash", // hard-denied field -> must be rejected
                    ["SafeEmail"] = Guid.NewGuid().ToString(), // raw GUID -> must be rejected
                }
            );

            wb.SaveAs(ms);
        }

        ms.Position = 0;
        var inspected = await _engine.ValidateAndInspectAsync(ms, "tampered.xlsx");
        inspected.Sheets[0].Headers.Should().Equal(["SafeName", "SafeEmail"]);

        ms.Position = 0;
        var rows = new List<SpreadsheetRow>();
        await foreach (var r in _engine.ReadRowsAsync(ms, "tampered.xlsx", "Data"))
        {
            rows.Add(r);
        }

        rows.Should().ContainSingle();
        rows[0].Cells.ContainsKey("PasswordHash").Should().BeFalse();
        rows[0].Cells["SafeName"].Should().Be("Omar");
        rows[0].Cells["SafeEmail"].Should().Be("omar@example.com");
    }

    [Fact]
    public async Task WriteReportWorkbookAsync_ExecutiveMultiSheet_ValidatesOpenXmlCleanly()
    {
        var brand = DocumentBrandContext.CreateScripeDefault("en", "Al Ahly SC");
        var model = new ReportDocumentModel(
            ReportKey: "crm.pipeline-summary",
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            Title: "CRM Pipeline Executive Report",
            GeneratedAtUtc: new DateTime(2026, 12, 11, 16, 0, 0, DateTimeKind.Utc),
            CategoryBadge: "EXECUTIVE",
            ScopeBadgeLabel: "Scope: All Branches",
            KpiCards:
            [
                new ReportKpiCard("Open Deals", "48", "+6"),
                new ReportKpiCard("Pipeline Value", "1,250,000 EGP", "+18%"),
            ],
            Sections:
            [
                new ReportTableSection(
                    Title: "Opportunities",
                    Columns:
                    [
                        new ReportColumnSpec(
                            "DealName",
                            "Deal Name",
                            "اسم الفرصة",
                            ReportColumnKind.Text
                        ),
                        new ReportColumnSpec(
                            "Phone",
                            "Contact Phone",
                            "هاتف العميل",
                            ReportColumnKind.Phone
                        ),
                        new ReportColumnSpec(
                            "Value",
                            "Deal Value",
                            "القيمة",
                            ReportColumnKind.Currency
                        ),
                        new ReportColumnSpec(
                            "CloseDate",
                            "Close Date",
                            "تاريخ الإغلاق",
                            ReportColumnKind.Date
                        ),
                    ],
                    Rows:
                    [
                        new Dictionary<string, string?>
                        {
                            ["DealName"] = "Annual Sponsorship",
                            ["Phone"] = "+201001234567",
                            ["Value"] = "500000.00",
                            ["CloseDate"] = "2026-12-31",
                        },
                    ]
                ),
            ]
        );

        var bytes = await _engine.WriteReportWorkbookAsync(model, brand);
        using var ms = new MemoryStream(bytes);
        using var doc = SpreadsheetDocument.Open(ms, isEditable: false);

        var validator = new OpenXmlValidator();
        validator.Validate(doc).Should().BeEmpty();

        var sheetNames = doc.WorkbookPart!.Workbook.Sheets!.Elements<Sheet>()
            .Select(s => s.Name!.Value)
            .ToList();
        sheetNames.Should().Contain("Executive Summary");
        sheetNames.Should().Contain("Opportunities");
    }

    [Fact]
    public async Task WriteRejectedWorkbookAsync_FiftyThousandRows_StreamsViaSaxWithLowMemoryAndZeroErrors()
    {
        const int rowCount = 50_000;
        var rows = new List<RejectedWorkbookRow>(rowCount);
        for (var i = 1; i <= rowCount; i++)
        {
            rows.Add(
                new RejectedWorkbookRow(
                    OriginalRowNumber: i + 1,
                    ErrorCode: "INVALID_PHONE",
                    ErrorColumn: "Phone",
                    ErrorMessage: i % 100 == 0
                        ? "=FORMULA_ERR"
                        : "Phone must be valid E.164 format",
                    CascadeParentRef: null,
                    OriginalCells: new Dictionary<string, string?>
                    {
                        ["FullName"] = $"Player {i}",
                        ["Phone"] = i == 1 ? "+201001234567" : "0100-bad",
                    }
                )
            );
        }

        var spec = new RejectedWorkbookSheetSpec(
            SheetName: "RejectedPlayers",
            EntityKey: "sports.player",
            Headers: ["FullName", "Phone"],
            Rows: rows
        );

        var beforeThreadAlloc = GC.GetAllocatedBytesForCurrentThread();
        var sw = Stopwatch.StartNew();

        using var ms = new MemoryStream();
        using var spyStream = new ProgressiveWriteSpyStream(ms);
        await _engine.WriteRejectedWorkbookAsync(spyStream, [spec]);
        sw.Stop();

        var afterThreadAlloc = GC.GetAllocatedBytesForCurrentThread();
        var bytesPerRowAllocated = (afterThreadAlloc - beforeThreadAlloc) / (double)rowCount;

        ms.Length.Should().BeGreaterThan(50_000);
        // Thread-isolated cumulative Gen0 allocation budget & progressive stream writes prove SAX O(1) streaming
        spyStream.WriteCallCount.Should().BeGreaterThan(5);
        bytesPerRowAllocated.Should().BeLessThan(16_384);

        ms.Position = 0;
        using var doc = SpreadsheetDocument.Open(ms, isEditable: false);
        var wsPart = (WorksheetPart)
            doc.WorkbookPart!.GetPartById(
                doc.WorkbookPart.Workbook.Sheets!.Elements<Sheet>().First().Id!.Value!
            );

        using var reader = DocumentFormat.OpenXml.OpenXmlReader.Create(wsPart);
        var readRowCount = 0;
        while (reader.Read())
        {
            if (reader.ElementType == typeof(Row) && !reader.IsEndElement)
            {
                readRowCount++;
            }
        }

        // 1 header row + 50,000 rejected data rows
        readRowCount.Should().Be(rowCount + 1);

        // Validate small rejected workbook with OpenXmlValidator as well
        using var sampleMs = new MemoryStream();
        await _engine.WriteRejectedWorkbookAsync(
            sampleMs,
            [spec with { Rows = rows.Take(5).ToList() }]
        );
        sampleMs.Position = 0;
        using var sampleDoc = SpreadsheetDocument.Open(sampleMs, isEditable: false);
        new OpenXmlValidator().Validate(sampleDoc).Should().BeEmpty();
    }

    private sealed class ProgressiveWriteSpyStream(Stream inner) : Stream
    {
        public int WriteCallCount { get; private set; }
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) =>
            inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

        public override void SetLength(long value) => inner.SetLength(value);

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (count > 0)
            {
                WriteCallCount++;
            }
            inner.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (!buffer.IsEmpty)
            {
                WriteCallCount++;
            }
            inner.Write(buffer);
        }
    }
}
