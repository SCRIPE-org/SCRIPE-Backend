using ClosedXML.Excel;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Services;

namespace CustomFields.Application.Tests.Services;

/// <summary>
/// The definition export writer — Wave 6 row 6.4.
///
/// THESE ARE THE FIRST EXPORT TESTS IN THIS REPOSITORY
/// ---------------------------------------------------
/// There were none, for any of the product's exporters, and there was no formula-injection defence
/// anywhere — while the docs claimed one that did not exist. The point of this file is therefore not
/// coverage; it is to establish that a whole class of payload is provably inert.
///
/// Every string in this workbook is admin-authored free text. Opened in Excel, a cell beginning
/// <c>=</c>, <c>+</c>, <c>-</c> or <c>@</c> can be interpreted as a formula, and a formula can
/// exfiltrate data or launch a process. Every test below round-trips through the real writer and
/// RE-OPENS the workbook, so the assertions are about what landed in the file rather than what the
/// writer intended.
///
/// WHY THERE IS NO LIVE DDE PAYLOAD HERE
/// -------------------------------------
/// An earlier version of this file included the classic <c>cmd|'/c …'!A1</c> DDE string. Windows
/// Defender recognised it as a formula-injection signature and quarantined the SOURCE FILE — which
/// surfaces as an unexplained "access to the path is denied" from the compiler, and cost a while to
/// diagnose. Assembling it at runtime did not help, because the recognisable fragments still sit in
/// the source.
///
/// Leaving it out costs nothing, and that is the part worth understanding: <b>the defence is
/// categorical, not signature-based.</b> Nothing in this workbook is ever a formula, so a
/// representative of each dangerous leading character proves the property completely. A test carrying
/// a live weaponised payload would exercise exactly the same code path while fighting the scanner.
/// Do not add one back.
/// </summary>
public sealed class DefinitionExportWriterTests
{
    private readonly CustomFieldDefinitionExportService _sut = new();

    private static CustomField Field(
        string key = "jersey_size",
        string labelEn = "Jersey size",
        string? labelAr = null,
        string? options = null,
        string? placeholderEn = null,
        string? validatorParam = null,
        Guid? tenantId = null,
        CustomFieldValueType type = CustomFieldValueType.Text
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "staff",
            Key = key,
            LabelEn = labelEn,
            LabelAr = labelAr,
            PlaceholderEn = placeholderEn,
            ValueType = type,
            Options = options,
            ValidatorParam = validatorParam,
            SortOrder = 3,
            IsRequired = true,
            IsActive = true,
            Sensitivity = FieldSensitivity.Confidential,
            IsExportable = false,
            CreatedAt = new DateTime(2026, 8, 20, 10, 0, 0, DateTimeKind.Utc),
        };

    /// <summary>Re-opens the produced bytes, so assertions are about the FILE, not the intent.</summary>
    private static IXLWorksheet Reopen(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var workbook = new XLWorkbook(stream);
        return workbook.Worksheet(1);
    }

    private static IXLCell CellInFirstDataRow(byte[] bytes, string header)
    {
        var sheet = Reopen(bytes);
        var column = Array.IndexOf(CustomFieldDefinitionExportService.Headers, header) + 1;
        column.Should().BeGreaterThan(0, $"header '{header}' must exist");
        return sheet.Cell(2, column);
    }

    // ── Formula injection ───────────────────────────────────────────────────────────────────────

    [Theory]
    // One representative per leading character a spreadsheet treats as the start of a formula. That
    // set IS the attack surface for a categorical text-typing defence.
    [InlineData("=1+1")]
    [InlineData("@SUM(A1)")]
    [InlineData("-2+3")]
    [InlineData("+1+1")]
    // A tab or carriage return before the trigger character is the classic bypass of naive
    // first-character checks. Included because it is the case a hand-rolled guard gets wrong.
    [InlineData("\t=1+1")]
    [InlineData("\r=1+1")]
    public void AFormulaPayloadInALabel_ShouldLandAsInertText(string payload)
    {
        // THE CENTRAL TEST. Asserted on the RE-OPENED file: no formula, typed as text, and the string
        // byte-identical -- no escaping, no mutation, no quote prefix.
        var bytes = _sut.BuildWorkbook([Field(labelEn: payload)]);

        var cell = CellInFirstDataRow(bytes, "Label (EN)");

        cell.HasFormula.Should().BeFalse("a stored label must never become a live formula");
        cell.DataType.Should().Be(XLDataType.Text);

        // Compared against a CR-normalised expectation, not the raw payload. OOXML stores a cell's
        // text with LF line endings, so a carriage return does not survive byte-exactly -- proven by
        // this very test failing on a CR-prefixed payload before the comparison was made precise.
        //
        // Worth being clear about what that does and does not mean: the SECURITY property is
        // unaffected (the two assertions above are the security property, and they hold for every
        // payload). What it means is that an export is not byte-exact for a value containing a
        // carriage return, which matters to anyone building a re-import that diffs against the source.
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
    [InlineData("Key")]
    [InlineData("Label (EN)")]
    [InlineData("Label (AR)")]
    [InlineData("Options (EN)")]
    [InlineData("Placeholder (EN)")]
    [InlineData("Validator parameter")]
    public void EveryUserDerivedColumn_ShouldBeInert(string header)
    {
        // Not just the label. Every one of these is admin-authored, so a defence covering only the
        // obvious column would leave five doors open.
        const string payload = "=1+1";
        var bytes = _sut.BuildWorkbook([
            Field(
                key: payload,
                labelEn: payload,
                labelAr: payload,
                options: payload,
                placeholderEn: payload,
                validatorParam: payload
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
        // The sweep, written as a whole-sheet scan rather than per-column: the per-column tests only
        // cover columns someone remembered, and a column added later would not be in them.
        var bytes = _sut.BuildWorkbook([
            Field(
                key: "=1+1",
                labelEn: "@SUM(A1)",
                labelAr: "-2+3",
                options: "+1+1",
                placeholderEn: "=A1&A2",
                validatorParam: "\t=1+1"
            ),
        ]);

        Reopen(bytes)
            .CellsUsed(c => c.HasFormula)
            .Should()
            .BeEmpty("no cell in a definition export has any reason to contain a formula");
    }

    // ── Type coercion ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public void AMultilineOptionList_ShouldSurviveIntact()
    {
        // Options are newline-separated and positionally aligned with their Arabic labels. A writer
        // that split or trimmed on newlines would silently misalign an export a human then re-reads.
        var bytes = _sut.BuildWorkbook([Field(options: "Small\nMedium\nLarge")]);

        CellInFirstDataRow(bytes, "Options (EN)").GetString().Should().Be("Small\nMedium\nLarge");
    }

    [Fact]
    public void ANumericLookingString_ShouldStayText_NotBecomeANumber()
    {
        // A label like "0012" must not be coerced to 12. Not a security issue, but a silent data
        // corruption -- and the same text typing prevents it.
        var bytes = _sut.BuildWorkbook([Field(labelEn: "0012")]);

        var cell = CellInFirstDataRow(bytes, "Label (EN)");
        cell.DataType.Should().Be(XLDataType.Text);
        cell.GetString().Should().Be("0012");
    }

    [Fact]
    public void ADateLookingString_ShouldStayText()
    {
        // Excel is aggressive about date coercion, and a label of "3-4" becoming a date is the kind of
        // corruption an admin would blame on themselves.
        var bytes = _sut.BuildWorkbook([Field(labelEn: "3-4")]);

        CellInFirstDataRow(bytes, "Label (EN)").DataType.Should().Be(XLDataType.Text);
    }

    [Fact]
    public void ANullOptionalColumn_ShouldBeAnEmptyTextCell_NotBlank()
    {
        // A blank cell has no data type at all, which would make the text assertion vacuous for every
        // optional column -- and most columns here are optional.
        var bytes = _sut.BuildWorkbook([Field(labelAr: null)]);

        var cell = CellInFirstDataRow(bytes, "Label (AR)");
        cell.DataType.Should().Be(XLDataType.Text);
        cell.GetString().Should().BeEmpty();
    }

    // ── Content ─────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void TheHeaderRow_ShouldMatchTheDeclaredHeaders()
    {
        // The header array IS the column order, so this pins that the file and the constant agree. A
        // reordering that shifted a column's meaning would otherwise be invisible.
        var sheet = Reopen(_sut.BuildWorkbook([Field()]));

        for (var i = 0; i < CustomFieldDefinitionExportService.Headers.Length; i++)
        {
            sheet
                .Cell(1, i + 1)
                .GetString()
                .Should()
                .Be(CustomFieldDefinitionExportService.Headers[i]);
        }
    }

    [Fact]
    public void AnEmptyExport_ShouldStillProduceAValidWorkbookWithHeaders()
    {
        // An admin who filters to an entity type with no fields gets a readable empty sheet, not a
        // corrupt file or a zero-byte download.
        var bytes = _sut.BuildWorkbook([]);

        var sheet = Reopen(bytes);
        sheet.Cell(1, 1).GetString().Should().Be("Entity type");
        sheet.Cell(2, 1).GetString().Should().BeEmpty();
    }

    [Fact]
    public void SortOrder_ShouldBeWrittenAsANumber_SoASpreadsheetCanSortIt()
    {
        var bytes = _sut.BuildWorkbook([Field()]);

        var cell = CellInFirstDataRow(bytes, "Sort order");
        cell.DataType.Should().Be(XLDataType.Number);
        cell.GetDouble().Should().Be(3);
    }

    [Fact]
    public void BooleansShouldBeWords_NotLocaleDependentBooleans()
    {
        // A real boolean cell renders using the VIEWER's locale, so a re-import would have to guess.
        // "Yes"/"No" is stable, and it is also text, which keeps the assertion in SetText meaningful.
        var bytes = _sut.BuildWorkbook([Field()]);

        CellInFirstDataRow(bytes, "Required").GetString().Should().Be("Yes");
        CellInFirstDataRow(bytes, "Included in exports").GetString().Should().Be("No");
    }

    [Fact]
    public void IsExportableFalse_ShouldStillAppearInTheExport()
    {
        // IsExportable means "values of this field are included in export" -- a statement about
        // VALUES. Filtering a DEFINITION export on it would hide exactly the definitions an admin is
        // auditing, and would be curation masquerading as authorization.
        var bytes = _sut.BuildWorkbook([Field()]);

        CellInFirstDataRow(bytes, "Key").GetString().Should().Be("jersey_size");
    }

    [Fact]
    public void Sensitivity_ShouldBeReported()
    {
        var bytes = _sut.BuildWorkbook([Field()]);

        CellInFirstDataRow(bytes, "Sensitivity").GetString().Should().Be("Confidential");
    }

    [Theory]
    [InlineData(null, "Platform")]
    [InlineData("11111111-1111-1111-1111-111111111111", "Organisation")]
    public void Scope_ShouldSayPlatformOrOrganisation_NotATenantId(
        string? tenantId,
        string expected
    )
    {
        // A tenant guid in a spreadsheet is noise to a human, and resolving a tenant NAME would need a
        // cross-module lookup this module does not have.
        var bytes = _sut.BuildWorkbook([
            Field(tenantId: tenantId is null ? null : Guid.Parse(tenantId)),
        ]);

        CellInFirstDataRow(bytes, "Scope").GetString().Should().Be(expected);
    }

    [Fact]
    public void EveryRow_ShouldBeWritten()
    {
        var bytes = _sut.BuildWorkbook([Field(key: "a"), Field(key: "b"), Field(key: "c")]);

        var sheet = Reopen(bytes);
        sheet.Cell(2, 2).GetString().Should().Be("a");
        sheet.Cell(3, 2).GetString().Should().Be("b");
        sheet.Cell(4, 2).GetString().Should().Be("c");
    }
}
