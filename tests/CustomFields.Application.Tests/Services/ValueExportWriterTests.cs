using ClosedXML.Excel;
using CustomFields.Application.Abstractions;
using CustomFields.Infrastructure.Services;

namespace CustomFields.Application.Tests.Services;

/// <summary>
/// The value-export writer — Wave 6 row 6.4's completion. Sibling of
/// <c>DefinitionExportWriterTests</c>, and testing <see cref="CustomFieldValueExportService"/>
/// (named for symmetry with its sibling <c>CustomFieldDefinitionExportService</c>; this file keeps the
/// filename the work package specified even though the class name differs).
///
/// EVERY ASSERTION ROUND-TRIPS THROUGH THE REAL WRITER AND RE-OPENS THE WORKBOOK, for the identical
/// reason <c>DefinitionExportWriterTests</c> does: the point is what landed in the FILE, not what the
/// writer intended. See that file's own doc comment for why no live weaponised DDE payload appears
/// here (Windows Defender quarantines the source file that contains one).
///
/// THIS WRITER IS HIGHER-STAKES THAN ITS SIBLING, not lower: every definitions-export column is
/// admin-authored, but this file's "Record" and "Value" columns are END-USER-authored — a person's own
/// name, and whatever they typed into a custom field. The formula-injection sweep below therefore
/// covers every string column the row carries, not a representative few.
/// </summary>
public sealed class ValueExportWriterTests
{
    private readonly CustomFieldValueExportService _sut = new();

    private static CustomFieldValueExportRow Row(
        string entityTypeKey = "hrms.staff-member",
        string recordLabel = "Ahmed Hassan",
        string recordId = "enc-record-1",
        string fieldKey = "jersey_size",
        string fieldId = "enc-field-1",
        string labelEn = "Jersey size",
        string? labelAr = null,
        string valueType = "Text",
        string sensitivity = "Confidential",
        string value = "Large"
    ) =>
        new(
            entityTypeKey,
            recordLabel,
            recordId,
            fieldKey,
            fieldId,
            labelEn,
            labelAr,
            valueType,
            sensitivity,
            value
        );

    private static IXLWorksheet Reopen(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var workbook = new XLWorkbook(stream);
        return workbook.Worksheet(1);
    }

    private static IXLCell CellInFirstDataRow(byte[] bytes, string header)
    {
        var sheet = Reopen(bytes);
        var column = Array.IndexOf(CustomFieldValueExportService.Headers, header) + 1;
        column.Should().BeGreaterThan(0, $"header '{header}' must exist");
        return sheet.Cell(2, column);
    }

    // ── Formula injection ───────────────────────────────────────────────────────────────────────

    [Theory]
    // One representative per leading character a spreadsheet treats as the start of a formula --
    // the categorical attack surface, same set DefinitionExportWriterTests pins.
    [InlineData("=1+1")]
    [InlineData("@SUM(A1)")]
    [InlineData("-2+3")]
    [InlineData("+1+1")]
    [InlineData("\t=1+1")]
    [InlineData("\r=1+1")]
    public void AFormulaPayloadInAStoredValue_ShouldLandAsInertText(string payload)
    {
        // THE CENTRAL TEST for this writer. "Value" is the one column that is, by definition, always
        // end-user data -- the exact column a real attacker would target.
        var bytes = _sut.BuildWorkbook([Row(value: payload)]);

        var cell = CellInFirstDataRow(bytes, "Value");

        cell.HasFormula.Should().BeFalse("a stored value must never become a live formula");
        cell.DataType.Should().Be(XLDataType.Text);
        cell.GetString()
            .Should()
            .Be(
                NormaliseLineEndings(payload),
                "the value must round-trip unmodified apart from OOXML's own CR-to-LF normalisation"
            );
    }

    /// <summary>OOXML stores cell text with LF endings; see the caller for why this exists.</summary>
    private static string NormaliseLineEndings(string value) =>
        value.Replace("\r\n", "\n").Replace("\r", "\n");

    [Theory]
    [InlineData("Entity type")]
    [InlineData("Record")]
    [InlineData("Record ID")]
    [InlineData("Field key")]
    [InlineData("Field ID")]
    [InlineData("Label (EN)")]
    [InlineData("Label (AR)")]
    [InlineData("Value type")]
    [InlineData("Sensitivity")]
    [InlineData("Value")]
    public void EveryColumn_ShouldBeInert(string header)
    {
        // Every column in this row is either admin-authored (Field key/labels) or end-user-authored
        // (Record, Value) -- so unlike the definitions writer, there is no "our own literal" column to
        // leave out of the sweep.
        const string payload = "=1+1";
        var bytes = _sut.BuildWorkbook([
            Row(
                entityTypeKey: payload,
                recordLabel: payload,
                recordId: payload,
                fieldKey: payload,
                fieldId: payload,
                labelEn: payload,
                labelAr: payload,
                valueType: payload,
                sensitivity: payload,
                value: payload
            ),
        ]);

        var cell = CellInFirstDataRow(bytes, header);

        cell.HasFormula.Should().BeFalse();
        cell.DataType.Should().Be(XLDataType.Text);
        cell.GetString().Should().Be(payload);
    }

    [Fact]
    public void NoCellAnywhereInTheWorkbook_ShouldCarryAFormula()
    {
        // The whole-sheet sweep: per-column tests only cover columns someone remembered, and a column
        // added later would not be in them.
        var bytes = _sut.BuildWorkbook([
            Row(
                entityTypeKey: "=1+1",
                recordLabel: "@SUM(A1)",
                recordId: "-2+3",
                fieldKey: "+1+1",
                fieldId: "=A1&A2",
                labelEn: "\t=1+1",
                labelAr: "\r=1+1",
                valueType: "=1+1",
                sensitivity: "=1+1",
                value: "=cmd|' /c calc'!A1"
            ),
        ]);

        Reopen(bytes)
            .CellsUsed(c => c.HasFormula)
            .Should()
            .BeEmpty("no cell in a value export has any reason to contain a formula");
    }

    // ── Type coercion ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public void ANumericLookingValue_ShouldStayText_NotBecomeANumber()
    {
        // A stored Text value of "0012" must not be coerced to 12 -- silent data corruption, and the
        // same text typing prevents it regardless of the field's own declared value type.
        var bytes = _sut.BuildWorkbook([Row(value: "0012")]);

        var cell = CellInFirstDataRow(bytes, "Value");
        cell.DataType.Should().Be(XLDataType.Text);
        cell.GetString().Should().Be("0012");
    }

    [Fact]
    public void ADateLookingValue_ShouldStayText()
    {
        var bytes = _sut.BuildWorkbook([Row(value: "3-4")]);

        CellInFirstDataRow(bytes, "Value").DataType.Should().Be(XLDataType.Text);
    }

    [Fact]
    public void AMultiSelectStyleValue_ShouldSurviveIntact()
    {
        // The handler joins a MultiSelect projection's options with "\n" before handing the row to
        // this writer -- prove the writer does not itself split or trim on newlines.
        var bytes = _sut.BuildWorkbook([Row(value: "Football\nBasketball\nSwimming")]);

        CellInFirstDataRow(bytes, "Value")
            .GetString()
            .Should()
            .Be("Football\nBasketball\nSwimming");
    }

    [Fact]
    public void ANullLabelAr_ShouldBeAnEmptyTextCell_NotBlank()
    {
        // A blank cell has no data type at all, which would make the text assertion vacuous.
        var bytes = _sut.BuildWorkbook([Row(labelAr: null)]);

        var cell = CellInFirstDataRow(bytes, "Label (AR)");
        cell.DataType.Should().Be(XLDataType.Text);
        cell.GetString().Should().BeEmpty();
    }

    [Fact]
    public void AnUnsetValue_ShouldBeAnEmptyTextCell_NotBlank()
    {
        // The handler's contract is "empty string, never null" for a field the owner has no stored
        // value for -- pinned here on the writer side too.
        var bytes = _sut.BuildWorkbook([Row(value: string.Empty)]);

        var cell = CellInFirstDataRow(bytes, "Value");
        cell.DataType.Should().Be(XLDataType.Text);
        cell.GetString().Should().BeEmpty();
    }

    // ── Content ─────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void TheHeaderRow_ShouldMatchTheDeclaredHeaders()
    {
        var sheet = Reopen(_sut.BuildWorkbook([Row()]));

        for (var i = 0; i < CustomFieldValueExportService.Headers.Length; i++)
        {
            sheet.Cell(1, i + 1).GetString().Should().Be(CustomFieldValueExportService.Headers[i]);
        }
    }

    [Fact]
    public void AnEmptyExport_ShouldStillProduceAValidWorkbookWithHeaders()
    {
        // No accessible owner records, or no visible fields -- either way, a readable empty sheet, not
        // a corrupt file.
        var bytes = _sut.BuildWorkbook([]);

        var sheet = Reopen(bytes);
        sheet.Cell(1, 1).GetString().Should().Be("Entity type");
        sheet.Cell(2, 1).GetString().Should().BeEmpty();
    }

    [Fact]
    public void EveryRow_ShouldBeWritten()
    {
        var bytes = _sut.BuildWorkbook([
            Row(fieldKey: "a"),
            Row(fieldKey: "b"),
            Row(fieldKey: "c"),
        ]);

        var sheet = Reopen(bytes);
        sheet.Cell(2, 4).GetString().Should().Be("a");
        sheet.Cell(3, 4).GetString().Should().Be("b");
        sheet.Cell(4, 4).GetString().Should().Be("c");
    }

    [Fact]
    public void LongFormat_ShouldRepeatTheOwnerAcrossOneRowPerField()
    {
        // The handler emits one row per (owner, field) -- the writer's job is only to write every row
        // it is handed, including a repeated Record/Record ID across consecutive rows.
        var bytes = _sut.BuildWorkbook([
            Row(recordId: "enc-owner-1", fieldKey: "shirt_size", value: "Large"),
            Row(recordId: "enc-owner-1", fieldKey: "shoe_size", value: "42"),
        ]);

        var sheet = Reopen(bytes);
        sheet.Cell(2, 3).GetString().Should().Be("enc-owner-1");
        sheet.Cell(3, 3).GetString().Should().Be("enc-owner-1");
        sheet.Cell(2, 4).GetString().Should().Be("shirt_size");
        sheet.Cell(3, 4).GetString().Should().Be("shoe_size");
    }
}
