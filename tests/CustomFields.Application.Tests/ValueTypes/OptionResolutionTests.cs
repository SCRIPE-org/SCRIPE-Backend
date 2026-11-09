using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.1 Task 8 (ruling R9.2). OptionResolution is the ONE shared match rule
/// Select's single ValueOptionId resolution and MultiSelect's child-row
/// resolution both now go through -- extracted out of
/// SaveEntityCustomFieldValuesCommandHandler's own option-write seam. These
/// tests pin ResolveSingle's/ResolveMany's behavior directly, independent of
/// the command handler, so the match rule itself has its own coverage rather
/// than only being exercised indirectly through SaveEntityCustomFieldValuesCommandHandlerTests.
/// </summary>
public sealed class OptionResolutionTests
{
    private static FieldOption Option(
        Guid id,
        string label,
        int sortOrder,
        FieldOptionStatus status = FieldOptionStatus.Active
    ) =>
        new()
        {
            Id = id,
            LabelEn = label,
            SortOrder = sortOrder,
            Status = status,
            Key = $"opt-{sortOrder}",
        };

    // ---- ResolveSingle --------------------------------------------------

    [Fact]
    public void ResolveSingle_ShouldReturnMatchingId_ForAnExactLabelMatch()
    {
        var redId = Guid.NewGuid();
        var options = new List<FieldOption>
        {
            Option(redId, "Red", 1),
            Option(Guid.NewGuid(), "Blue", 2),
        };

        OptionResolution.ResolveSingle(options, "Red").Should().Be(redId);
    }

    [Fact]
    public void ResolveSingle_ShouldReturnNull_ForNullLabel() =>
        OptionResolution.ResolveSingle(new List<FieldOption>(), null).Should().BeNull();

    [Fact]
    public void ResolveSingle_ShouldReturnNull_WhenNoOptionMatches() =>
        OptionResolution
            .ResolveSingle(new List<FieldOption> { Option(Guid.NewGuid(), "Red", 1) }, "Purple")
            .Should()
            .BeNull();

    [Fact]
    public void ResolveSingle_ShouldIgnoreDeactivatedOptions()
    {
        var deactivatedId = Guid.NewGuid();
        var options = new List<FieldOption>
        {
            Option(deactivatedId, "Red", 1, FieldOptionStatus.Deactivated),
        };

        OptionResolution.ResolveSingle(options, "Red").Should().BeNull();
    }

    [Fact]
    public void ResolveSingle_ShouldBeCaseSensitive()
    {
        var options = new List<FieldOption> { Option(Guid.NewGuid(), "Red", 1) };

        OptionResolution.ResolveSingle(options, "red").Should().BeNull();
    }

    [Fact]
    public void ResolveSingle_ShouldPreferLowestSortOrder_WhenTwoActiveOptionsShareALabel()
    {
        // Legal: FieldOption.Key is positional, not label-derived, so a duplicate
        // LabelEn across two options of the same version is possible.
        var lowerSortOrderId = Guid.NewGuid();
        var options = new List<FieldOption>
        {
            Option(Guid.NewGuid(), "Red", 5),
            Option(lowerSortOrderId, "Red", 1),
        };

        OptionResolution.ResolveSingle(options, "Red").Should().Be(lowerSortOrderId);
    }

    // ---- ResolveMany ------------------------------------------------------

    [Fact]
    public void ResolveMany_ShouldResolveEachLabel_PreservingCallerOrder_NotFieldOptionSortOrder()
    {
        var redId = Guid.NewGuid();
        var blueId = Guid.NewGuid();
        var greenId = Guid.NewGuid();
        // FieldOption.SortOrder (display order) is Blue=1, Green=2, Red=3 -- the
        // opposite of the caller's selection order below.
        var options = new List<FieldOption>
        {
            Option(blueId, "Blue", 1),
            Option(greenId, "Green", 2),
            Option(redId, "Red", 3),
        };

        var resolved = OptionResolution.ResolveMany(
            options,
            new List<string> { "Red", "Blue", "Green" }
        );

        resolved.Select(r => r.FieldOptionId).Should().Equal(redId, blueId, greenId);
        resolved.Select(r => r.Label).Should().Equal("Red", "Blue", "Green");
    }

    [Fact]
    public void ResolveMany_ShouldOmitAnUnmatchedLabel_RatherThanThrowing()
    {
        var redId = Guid.NewGuid();
        var options = new List<FieldOption> { Option(redId, "Red", 1) };

        // "Purple" has no Active match (e.g. deactivated between Validate and this
        // resolution) -- omitted, not thrown, same degrade ResolveSingle already has.
        var resolved = OptionResolution.ResolveMany(options, new List<string> { "Red", "Purple" });

        resolved.Should().ContainSingle(r => r.FieldOptionId == redId && r.Label == "Red");
    }

    [Fact]
    public void ResolveMany_ShouldReturnEmpty_ForAnEmptyLabelList() =>
        OptionResolution
            .ResolveMany(new List<FieldOption>(), new List<string>())
            .Should()
            .BeEmpty();
}
