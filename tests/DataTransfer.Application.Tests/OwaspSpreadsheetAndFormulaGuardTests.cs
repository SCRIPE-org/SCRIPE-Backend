using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;

namespace DataTransfer.Application.Tests;

public sealed class OwaspSpreadsheetAndFormulaGuardTests
{
    private readonly OwaspSpreadsheetSecurityValidator _validator = new();
    private readonly SpreadsheetStreamEngine _streamEngine = new();

    [Theory]
    [InlineData("athletes.xlsx", SpreadsheetFormat.Xlsx)]
    [InlineData("ATHLETES.XLSX", SpreadsheetFormat.Xlsx)]
    [InlineData("contacts.csv", SpreadsheetFormat.Csv)]
    [InlineData("roster.tsv", SpreadsheetFormat.Tsv)]
    public void DetectFormatFromExtension_ValidExtensions_ReturnsExpectedFormat(
        string fileName,
        SpreadsheetFormat expected
    )
    {
        var result = OwaspSpreadsheetSecurityValidator.DetectFormatFromExtension(fileName);
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("macro-book.xlsm")]
    [InlineData("payload.exe")]
    [InlineData("legacy.xls")]
    [InlineData("notes.txt")]
    [InlineData("noextension")]
    public void DetectFormatFromExtension_UnsupportedExtensions_ThrowsInvalidOperationException(
        string fileName
    )
    {
        var act = () => OwaspSpreadsheetSecurityValidator.DetectFormatFromExtension(fileName);
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task ValidateStreamAsync_BadMagicBytesForXlsx_ThrowsInvalidOperationException()
    {
        using var stream = new MemoryStream(
            Encoding.UTF8.GetBytes("NOT_A_VALID_ZIP_OR_XLSX_STREAM")
        );

        var act = () => _validator.ValidateStreamAsync(stream, "spoofed.xlsx");

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*Invalid .xlsx signature*");
    }

    [Fact]
    public async Task ValidateStreamAsync_XlsxContainingVbaProjectBin_RejectsMacroWorkbook()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZipEntry(
                archive,
                "[Content_Types].xml",
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>"
            );
            WriteZipEntry(archive, "xl/vbaProject.bin", "FAKE_VBA_BINARY");
        }
        ms.Position = 0;

        var act = () => _validator.ValidateStreamAsync(ms, "macro.xlsx");

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Macro-enabled*");
    }

    [Fact]
    public async Task ValidateStreamAsync_XlsxWithDtdXxeXml_RejectsArchive()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            const string xxeXml = """
                <?xml version="1.0" encoding="utf-8"?>
                <!DOCTYPE foo [ <!ENTITY xxe SYSTEM "file:///etc/passwd"> ]>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"></Types>
                """;
            WriteZipEntry(archive, "[Content_Types].xml", xxeXml);
        }
        ms.Position = 0;

        var act = () => _validator.ValidateStreamAsync(ms, "xxe.xlsx");

        await act.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task ValidateStreamAsync_ValidClosedXmlXlsx_SucceedsAndReturnsXlsx()
    {
        using var ms = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add("Players");
            ws.Cell(1, 1).Value = "FullName";
            ws.Cell(2, 1).Value = "Ahmed Hassan";
            wb.SaveAs(ms);
        }
        ms.Position = 0;

        var format = await _validator.ValidateStreamAsync(ms, "players.xlsx");

        format.Should().Be(SpreadsheetFormat.Xlsx);
        ms.Position.Should().Be(0);
    }

    [Fact]
    public async Task ValidateStreamAsync_ValidStreamEngineXlsx_SucceedsAndReturnsXlsx()
    {
        var descriptor = new DataExchangeEntityDescriptor(
            EntityKey: "test.player",
            OwningModule: "Test",
            DisplayNameEn: "Player",
            DisplayNameAr: "لاعب",
            DescriptionEn: "Test player",
            DescriptionAr: "لاعب اختبار",
            RequiredFeatureKey: string.Empty,
            ModuleImportFeatureKey: string.Empty,
            RequiredImportPermission: "test.import",
            RequiredExportPermission: "test.export",
            RequiredCreatePermission: "test.create",
            RequiredUpdatePermission: "test.update",
            RequiredViewPermission: "test.view",
            QuotaResourceType: null,
            SupportsBulkAutoCreateLookup: false,
            SupportsIdentityOnboardingModes: false,
            SupportedModes: [DataExchangeImportMode.Insert],
            ParentEntityKeys: [],
            Columns:
            [
                new DataExchangeColumnDescriptor(
                    Key: "FullName",
                    DisplayNameEn: "Full Name",
                    DisplayNameAr: "الاسم الكامل",
                    DataType: DataExchangeColumnType.String,
                    IsRequired: true,
                    SampleValueEn: "Omar Salah"
                ),
            ]
        );

        using var ms = new MemoryStream();
        await _streamEngine.WriteMultiTabTemplateAsync(
            ms,
            SpreadsheetFormat.Xlsx,
            [new MultiTabTemplateSheetSpec("Players", "test.player", descriptor)]
        );
        ms.Position = 0;

        var format = await _validator.ValidateStreamAsync(ms, "template.xlsx");

        format.Should().Be(SpreadsheetFormat.Xlsx);
    }

    [Theory]
    [InlineData("contacts.csv", SpreadsheetFormat.Csv, "Name,City\nأحمد,القاهرة\n")]
    [InlineData("contacts.tsv", SpreadsheetFormat.Tsv, "Name\tCity\nSara\tRiyadh\n")]
    public async Task ValidateStreamAsync_ValidUtf8DelimitedFiles_Succeeds(
        string fileName,
        SpreadsheetFormat expected,
        string content
    )
    {
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(content));

        var format = await _validator.ValidateStreamAsync(ms, fileName);

        format.Should().Be(expected);
        ms.Position.Should().Be(0);
    }

    [Fact]
    public async Task ValidateStreamAsync_BinarySignatureMasqueradingAsCsv_ThrowsInvalidOperationException()
    {
        using var ms = new MemoryStream([0x50, 0x4B, 0x03, 0x04, 0x14, 0x00]);

        var act = () => _validator.ValidateStreamAsync(ms, "fake.csv");

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*Binary file signature*");
    }

    [Fact]
    public void SanitizeCellText_StripsScriptHtmlTagsAndBidiControlsWhilePreservingArabic()
    {
        const string dirty = "مرحبا \u202E<script>alert('xss')</script><b>removed</b> Ahmed\u200F";

        var sanitized = OwaspSpreadsheetSecurityValidator.SanitizeCellText(dirty);

        sanitized.Should().NotContain("<script>");
        sanitized.Should().NotContain("alert");
        sanitized.Should().NotContain("<b>");
        sanitized.Should().NotContain("\u202E");
        sanitized.Should().NotContain("\u200F");
        sanitized.Should().Contain("مرحبا");
        sanitized.Should().Contain("Ahmed");
    }

    [Theory]
    [InlineData("=SUM(A1:A2)", "'=SUM(A1:A2)")]
    [InlineData("+201001234567", "'+201001234567")]
    [InlineData("-42.5", "'-42.5")]
    [InlineData("@cmd|' /C calc'!A0", "'@cmd|' /C calc'!A0")]
    [InlineData("\t1+1", "'\t1+1")]
    [InlineData("\r=1+1", "'\r=1+1")]
    [InlineData("  =HYPERLINK(\"http://evil\")", "'  =HYPERLINK(\"http://evil\")")]
    [InlineData("Normal Player Name", "Normal Player Name")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void CsvFormulaGuard_Neutralize_PrefixesTriggerCharactersSafely(
        string? input,
        string expected
    )
    {
        var result = CsvFormulaGuard.Neutralize(input);
        result.Should().Be(expected);
    }

    [Fact]
    public void CsvFormulaGuard_StripBidiControls_RemovesAllOverrideAndIsolateRunes()
    {
        const string withBidi =
            "\u200E\u200F\u202A\u202B\u202C\u202D\u202E\u2066\u2067\u2068\u2069أحمد حسن";

        var stripped = CsvFormulaGuard.StripBidiControls(withBidi);

        stripped.Should().Be("أحمد حسن");
    }

    [Fact]
    public void DetectFormatFromExtension_And_Ole2Magic_RejectLegacyXlsWithClearMessage()
    {
        var extAct = () =>
            OwaspSpreadsheetSecurityValidator.DetectFormatFromExtension("old-export.xls");
        extAct
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Legacy .xls binary format is not supported*");
    }

    [Theory]
    [InlineData("spoofed.xlsx")]
    [InlineData("spoofed.csv")]
    public async Task ValidateStreamAsync_LegacyXlsOle2MagicBytes_ThrowsClear422Message(
        string fileName
    )
    {
        using var ms = new MemoryStream([0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]);

        var act = () => _validator.ValidateStreamAsync(ms, fileName);

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*Legacy .xls binary format is not supported*");
    }

    [Theory]
    [InlineData("xl/macrosheets/sheet1.xml", "<worksheet/>")]
    [InlineData("xl/activeX/activeX1.xml", "<ax/>")]
    [InlineData("xl/embeddings/oleObject1.bin", "PAYLOAD")]
    [InlineData("xl/externalLinks/externalLink1.xml", "<externalLink/>")]
    public async Task ValidateStreamAsync_BlockedOpenXmlParts_RejectsArchive(
        string blockedPart,
        string content
    )
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZipEntry(
                archive,
                "[Content_Types].xml",
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>"
            );
            WriteZipEntry(archive, blockedPart, content);
        }
        ms.Position = 0;

        var act = () => _validator.ValidateStreamAsync(ms, "malicious.xlsx");

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory]
    [InlineData(
        """<Relationships><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink" Target="https://evil.example/leak" TargetMode="External"/></Relationships>"""
    )]
    [InlineData(
        """<Relationships><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink" Target="\\fileserver\share\payload.xlsx"/></Relationships>"""
    )]
    public async Task ValidateStreamAsync_RelsExternalOrUncTarget_RejectsArchive(string relsXml)
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZipEntry(
                archive,
                "[Content_Types].xml",
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>"
            );
            WriteZipEntry(archive, "_rels/.rels", relsXml);
        }
        ms.Position = 0;

        var act = () => _validator.ValidateStreamAsync(ms, "external-rel.xlsx");

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*External*");
    }

    [Fact]
    public async Task ValidateStreamAsync_XmlExceeding512NodesBeforeLateXxeOrRatioBomb_ScansFullStreamAndRejects()
    {
        // Place valid compressed entry > 1 MB compressed ratio > 100x (~1.2 MB of zeros)
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZipEntry(
                archive,
                "[Content_Types].xml",
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>"
            );
            var bigEntry = archive.CreateEntry(
                "xl/worksheets/sheet1.xml",
                CompressionLevel.SmallestSize
            );
            using var writer = new StreamWriter(bigEntry.Open(), new UTF8Encoding(false));
            writer.Write("<worksheet><sheetData>");
            for (var i = 0; i < 600; i++)
                writer.Write("<row r=\"1\"><c r=\"A1\"/></row>");
            writer.Write(new string(' ', 2_000_000));
            writer.Write("</sheetData></worksheet>");
        }
        ms.Position = 0;

        var act = () => _validator.ValidateStreamAsync(ms, "ratio-bomb.xlsx");

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*compression ratio*");
    }

    [Fact]
    public async Task ValidateStreamAsync_DelimitedCsvWithNulBytePast4096_RejectsFullScan()
    {
        var bytes = new byte[10_000];
        var prefix = Encoding.UTF8.GetBytes("Name,Email\n");
        Array.Copy(prefix, bytes, prefix.Length);
        Array.Fill(bytes, (byte)'a', prefix.Length, bytes.Length - prefix.Length);
        bytes[7500] = 0x00;

        using var ms = new MemoryStream(bytes);

        var act = () => _validator.ValidateStreamAsync(ms, "late-nul.csv");

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Binary NUL*");
    }

    [Theory]
    [InlineData("\u200B=cmd()")]
    [InlineData("\uFEFF  \u200D+20100123")]
    [InlineData("\t\u200B@SUM(A1:A2)")]
    public void CsvFormulaGuard_Neutralize_DetectsTriggersAfterUnicodeFormatChars(string malicious)
    {
        CsvFormulaGuard.Neutralize(malicious).Should().StartWith("'");
    }

    [Fact]
    public void SanitizeCellText_PreservesPlainMathOperatorsAndAmpersands_WhileBlockingScriptsAndDangerousUris()
    {
        OwaspSpreadsheetSecurityValidator
            .SanitizeCellText("Tom & Jerry < 5 > 2")
            .Should()
            .Be("Tom & Jerry < 5 > 2");
        OwaspSpreadsheetSecurityValidator
            .SanitizeCellText("A & B <script>alert(1)</script>")
            .Should()
            .Be("A & B ");
        OwaspSpreadsheetSecurityValidator
            .SanitizeCellText("javascript:alert(1)")
            .Should()
            .NotContain("javascript:");
    }

    private static void WriteZipEntry(ZipArchive archive, string entryName, string content)
    {
        var entry = archive.CreateEntry(entryName);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
