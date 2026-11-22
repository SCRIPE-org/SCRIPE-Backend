using System.Text.Json;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.1 Task 8 (rulings R5, R9). Covers MultiSelect's scalar half only --
/// Parse/IsEmpty/Validate/Write/Project against the shared ValueColumnWriter/
/// Reader, the same surface every other IValueTypeHandler test file covers.
/// The child-row half (EntityFieldValueOption creation/diff via
/// OptionResolution) is deliberately handler-EXTERNAL (R9.2) and is covered by
/// SaveEntityCustomFieldValuesCommandHandlerTests instead, not here.
/// </summary>
public sealed class MultiSelectValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private MultiSelectValueTypeHandler CreateHandler() => new(_localizer);

    private static CustomField Definition(
        string options = "Red\nGreen\nBlue",
        string key = "colors"
    ) =>
        new()
        {
            ValueType = CustomFieldValueType.MultiSelect,
            Key = key,
            Options = options,
        };

    [Fact]
    public void Type_ShouldBeMultiSelect() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.MultiSelect);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.multiSelect");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeTrue();
        descriptor.FieldConfigType.Should().Be("multi-select");
    }

    // ---- Parse ----------------------------------------------------------

    [Fact]
    public void Parse_ShouldReturnNull_ForNullRaw()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse(null);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldPassThroughADirectlyConstructedList_ForInProcessCallers()
    {
        var direct = new List<string> { "Red", "Blue" };

        var (scalar, wasExtractable) = CreateHandler().Parse(direct);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeSameAs(direct);
    }

    [Fact]
    public void Parse_ShouldExtractLabels_FromAJsonArray_PreservingOrder()
    {
        using var doc = JsonDocument.Parse("""["Blue","Red","Green"]""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        scalar
            .Should()
            .BeAssignableTo<IReadOnlyList<string>>()
            .Should()
            .BeEquivalentTo(["Blue", "Red", "Green"]);
    }

    [Fact]
    public void Parse_ShouldReturnEmptyList_ForAnEmptyJsonArray()
    {
        using var doc = JsonDocument.Parse("[]");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeAssignableTo<IReadOnlyList<string>>().Should().BeEmpty();
    }

    [Fact]
    public void Parse_ShouldReturnNull_ForAJsonNullElement()
    {
        using var doc = JsonDocument.Parse("null");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldFailClosed_ForABareJsonString_NotWrappedInAnArray()
    {
        // R9.3: MultiSelect has no single-scalar wire shape -- a lone string
        // submission is not "one selection", it's simply the wrong shape.
        using var doc = JsonDocument.Parse("\"Red\"");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldFailClosed_ForAJsonObject()
    {
        using var doc = JsonDocument.Parse("""{"value":"Red"}""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeFalse();
    }

    [Fact]
    public void Parse_ShouldFailTheWholePayloadClosed_ForANonStringArrayEntry()
    {
        // A number entry can never be a valid option label -- the WHOLE array is
        // rejected, not just the one bad entry silently dropped.
        using var doc = JsonDocument.Parse("""["Red",42,"Blue"]""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldFailTheWholePayloadClosed_ForANullArrayEntry()
    {
        using var doc = JsonDocument.Parse("""["Red",null,"Blue"]""");

        var (scalar, wasExtractable) = CreateHandler().Parse(doc.RootElement);

        wasExtractable.Should().BeFalse();
    }

    [Fact]
    public void Parse_ShouldFailClosed_ForSomeOtherClrShapeEntirely()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse(42m);

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    // ---- IsEmpty ----------------------------------------------------------

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNull() => CreateHandler().IsEmpty(null).Should().BeTrue();

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForAnEmptyList() =>
        CreateHandler().IsEmpty(new List<string>()).Should().BeTrue();

    [Fact]
    public void IsEmpty_ShouldBeFalse_ForANonEmptyList() =>
        CreateHandler().IsEmpty(new List<string> { "Red" }).Should().BeFalse();

    // ---- Validate -----------------------------------------------------------

    [Fact]
    public void Validate_ShouldSucceed_ForAllowedLabels_PreservingSubmittedOrder()
    {
        var result = CreateHandler().Validate(new List<string> { "Blue", "Red" }, Definition());

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Should()
            .BeAssignableTo<IReadOnlyList<string>>()
            .Should()
            .BeEquivalentTo(["Blue", "Red"]);
    }

    [Fact]
    public void Validate_ShouldTrimEachLabel()
    {
        var result = CreateHandler().Validate(new List<string> { " Red ", "Blue" }, Definition());

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Should()
            .BeAssignableTo<IReadOnlyList<string>>()
            .Should()
            .BeEquivalentTo(["Red", "Blue"]);
    }

    [Fact]
    public void Validate_ShouldSucceed_ForAnEmptyList()
    {
        var result = CreateHandler().Validate(new List<string>(), Definition());

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeAssignableTo<IReadOnlyList<string>>().Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldFail_ForALabelNotInAllowedOptions()
    {
        _localizer["customFields.values.selectInvalidOption", Arg.Any<object>()]
            .Returns("Invalid option");

        var result = CreateHandler().Validate(new List<string> { "Purple" }, Definition());

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Validate_ShouldPreserveCaseSensitivity_RejectingDifferentCasing()
    {
        _localizer["customFields.values.selectInvalidOption", Arg.Any<object>()]
            .Returns("Invalid option");

        var result = CreateHandler().Validate(new List<string> { "red" }, Definition());

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Validate_ShouldFail_ForADuplicateSelection()
    {
        _localizer["customFields.values.multiSelectDuplicateOption", Arg.Any<object>()]
            .Returns("Duplicate");

        var result = CreateHandler()
            .Validate(new List<string> { "Red", "Blue", "Red" }, Definition());

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.Unique);
    }

    [Fact]
    public void Validate_ShouldFail_WhenSelectionCountExceedsTheCeiling()
    {
        _localizer["customFields.values.multiSelectTooManySelections", Arg.Any<object>()]
            .Returns("Too many");
        var manyOptions = string.Join('\n', Enumerable.Range(1, 25).Select(i => $"Option{i}"));
        var definition = Definition(options: manyOptions);
        var submitted = Enumerable
            .Range(1, MultiSelectValueTypeHandler.MaxSelections + 1)
            .Select(i => $"Option{i}")
            .ToList();

        var result = CreateHandler().Validate(submitted, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.MaxLength);
    }

    [Fact]
    public void Validate_ShouldSucceed_WhenSelectionCountEqualsTheCeilingExactly()
    {
        var manyOptions = string.Join(
            '\n',
            Enumerable.Range(1, MultiSelectValueTypeHandler.MaxSelections).Select(i => $"Option{i}")
        );
        var definition = Definition(options: manyOptions);
        var submitted = Enumerable
            .Range(1, MultiSelectValueTypeHandler.MaxSelections)
            .Select(i => $"Option{i}")
            .ToList();

        var result = CreateHandler().Validate(submitted, definition);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void MaxSelections_ShouldBe19()
    {
        // R5's own derivation: ValueText is 4000 wide, FieldOption.LabelEn is 200 --
        // 201*N - 1 <= 4000 solves to N <= 19.907, so 19 is the largest count that
        // can never overflow ValueText regardless of label length.
        MultiSelectValueTypeHandler.MaxSelections.Should().Be(19);
    }

    // ---- Write / SerializeLabels ------------------------------------------

    [Fact]
    public void Write_ShouldSetTextColumnToNewlineJoinedLabels_AndNullEveryOtherColumn()
    {
        string? text = "sentinel";
        decimal? number = 1;
        bool? boolean = true;
        DateTime? date = DateTime.UtcNow;
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = "sentinel";
        string? longText = "sentinel";
        string? currencyCode = "sentinel";

        CreateHandler()
            .Write(
                new List<string> { "Red", "Blue" },
                new ValueColumnWriter(
                    v => text = v,
                    v => number = v,
                    v => boolean = v,
                    v => date = v,
                    v => dateOnly = v,
                    v => timeZoneId = v,
                    v => longText = v,
                    v => currencyCode = v,
                    _ => { },
                    _ => { }
                )
            );

        text.Should().Be("Red\nBlue");
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().BeNull();
        timeZoneId.Should().BeNull();
        longText.Should().BeNull();
        currencyCode.Should().Be("sentinel");
    }

    [Fact]
    public void Write_ShouldSetTextColumnToNull_ForAnEmptyList()
    {
        string? text = "sentinel";

        CreateHandler()
            .Write(
                new List<string>(),
                new ValueColumnWriter(
                    v => text = v,
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { },
                    _ => { }
                )
            );

        text.Should().BeNull();
    }

    [Fact]
    public void SerializeLabels_ShouldJoinWithNewlines_InGivenOrder() =>
        MultiSelectValueTypeHandler
            .SerializeLabels(new List<string> { "Red", "Green", "Blue" })
            .Should()
            .Be("Red\nGreen\nBlue");

    [Fact]
    public void SerializeLabels_ShouldReturnNull_ForNullOrEmpty()
    {
        MultiSelectValueTypeHandler.SerializeLabels(null).Should().BeNull();
        MultiSelectValueTypeHandler.SerializeLabels(new List<string>()).Should().BeNull();
    }

    // ---- Project ------------------------------------------------------------

    [Fact]
    public void Project_ShouldSplitValueTextBackIntoLabels_InStoredOrder() =>
        CreateHandler()
            .Project(
                new ValueColumnReader(
                    "Red\nGreen\nBlue",
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null
                )
            )
            .Should()
            .BeAssignableTo<IReadOnlyList<string>>()
            .Should()
            .BeEquivalentTo(["Red", "Green", "Blue"]);

    [Fact]
    public void Project_ShouldReturnNull_ForNullValueText() =>
        CreateHandler()
            .Project(
                new ValueColumnReader(null, null, null, null, null, null, null, null, null, null)
            )
            .Should()
            .BeNull();

    [Fact]
    public void Project_ShouldReturnNull_ForEmptyValueText() =>
        CreateHandler()
            .Project(
                new ValueColumnReader(
                    string.Empty,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null
                )
            )
            .Should()
            .BeNull();

    [Fact]
    public void Project_RoundTrips_WriteThenProject_ForTheSameLabelSet()
    {
        var handler = CreateHandler();
        string? text = null;
        var labels = new List<string> { "Red", "Green", "Blue" };

        handler.Write(
            labels,
            new ValueColumnWriter(
                v => text = v,
                _ => { },
                _ => { },
                _ => { },
                _ => { },
                _ => { },
                _ => { },
                _ => { },
                _ => { },
                _ => { }
            )
        );
        var projected = handler.Project(
            new ValueColumnReader(text, null, null, null, null, null, null, null, null, null)
        );

        projected.Should().BeAssignableTo<IReadOnlyList<string>>().Should().BeEquivalentTo(labels);
    }
}
