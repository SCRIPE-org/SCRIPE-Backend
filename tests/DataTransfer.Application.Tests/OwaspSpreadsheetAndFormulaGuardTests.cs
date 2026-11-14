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
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("NOT_A_VALID_ZIP_OR_XLSX_STREAM"));

        var act = () => _validator.ValidateStreamAsync(stream, "spoofed.xlsx");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Invalid .xlsx signature*");
    }

    [Fact]
    public async Task ValidateStreamAsync_XlsxContainingVbaProjectBin_RejectsMacroWorkbook()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZipEntry(archive, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"></Types>");
            WriteZipEntry(archive, "xl/vbaProject.bin", "FAKE_VBA_BINARY");
        }
        ms.Position = 0;

        var act = () => _validator.ValidateStreamAsync(ms, "macro.xlsx");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Macro-enabled*");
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

        await act.Should().ThrowAsync<InvalidOperationException>()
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
        const string withBidi = "\u200E\u200F\u202A\u202B\u202C\u202D\u202E\u2066\u2067\u2068\u2069أحمد حسن";

        var stripped = CsvFormulaGuard.StripBidiControls(withBidi);

        stripped.Should().Be("أحمد حسن");
    }

    private static void WriteZipEntry(ZipArchive archive, string entryName, string content)
    {
        var entry = archive.CreateEntry(entryName);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
