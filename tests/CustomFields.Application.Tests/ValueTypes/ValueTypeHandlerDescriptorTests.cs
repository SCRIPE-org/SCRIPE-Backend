using System.Collections.Generic;
using System.Linq;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using Microsoft.Extensions.Logging.Abstractions;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Completeness check for IValueTypeHandler.Descriptor (Wave 2 Step 2.2 Task 9)
/// -- confirms every one of the 5 real handlers exposes a non-null,
/// well-formed Descriptor, in ValueTypeHandlerRegistryTests' own
/// focused-Fact-per-invariant style (one behavior per test, iterated across
/// all handler instances rather than one mega-assertion). Each handler's own
/// dedicated *ValueTypeHandlerTests.cs file additionally pins its exact
/// Descriptor field values; this file only asserts the cross-cutting
/// "well-formed for all 5, one per handler, no accidental blank/duplicate"
/// invariants that only make sense checked across the whole set.
/// </summary>
public sealed class ValueTypeHandlerDescriptorTests
{
    private static readonly string[] KnownBadgeVariants =
        { "default", "secondary", "info", "success", "warning" };

    private static readonly string[] KnownFieldConfigTypes =
        { "text", "number", "switch", "date", "select" };

    private static IReadOnlyList<IValueTypeHandler> AllHandlers()
    {
        var localizer = Substitute.For<ILocalizer>();
        return new IValueTypeHandler[]
        {
            new TextValueTypeHandler(localizer, NullLogger<TextValueTypeHandler>.Instance),
            new NumberValueTypeHandler(localizer),
            new BooleanValueTypeHandler(localizer),
            new DateValueTypeHandler(localizer),
            new SelectValueTypeHandler(localizer),
        };
    }

    [Fact]
    public void Descriptor_ShouldBeNonNull_ForEveryHandler()
    {
        foreach (var handler in AllHandlers())
        {
            handler.Descriptor.Should().NotBeNull();
        }
    }

    [Fact]
    public void Descriptor_ShouldCoverAllFiveKnownValueTypes_ExactlyOnce()
    {
        var types = AllHandlers().Select(h => h.Type).ToList();

        types.Should().BeEquivalentTo(new[]
        {
            CustomFieldValueType.Text,
            CustomFieldValueType.Number,
            CustomFieldValueType.Boolean,
            CustomFieldValueType.Date,
            CustomFieldValueType.Select,
        });
        types.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Descriptor_LabelKey_ShouldBeNonBlank_AndUnderTheValueTypesNamespace_ForEveryHandler()
    {
        foreach (var handler in AllHandlers())
        {
            handler.Descriptor.LabelKey.Should().NotBeNullOrWhiteSpace();
            handler.Descriptor.LabelKey.Should().StartWith("customField.valueTypes.");
        }
    }

    [Fact]
    public void Descriptor_LabelKeys_ShouldBeUnique_AcrossAllHandlers()
    {
        var labelKeys = AllHandlers().Select(h => h.Descriptor.LabelKey).ToList();

        labelKeys.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Descriptor_BadgeVariant_ShouldBeANonBlankKnownVariant_ForEveryHandler()
    {
        foreach (var handler in AllHandlers())
        {
            handler.Descriptor.BadgeVariant.Should().NotBeNullOrWhiteSpace();
            handler.Descriptor.BadgeVariant.Should().BeOneOf(KnownBadgeVariants);
        }
    }

    [Fact]
    public void Descriptor_FieldConfigType_ShouldBeANonBlankKnownType_ForEveryHandler()
    {
        foreach (var handler in AllHandlers())
        {
            handler.Descriptor.FieldConfigType.Should().NotBeNullOrWhiteSpace();
            handler.Descriptor.FieldConfigType.Should().BeOneOf(KnownFieldConfigTypes);
        }
    }

    [Fact]
    public void Descriptor_HasOptions_ShouldBeTrue_OnlyForSelect()
    {
        foreach (var handler in AllHandlers())
        {
            handler.Descriptor.HasOptions.Should().Be(handler.Type == CustomFieldValueType.Select);
        }
    }

    [Fact]
    public void Descriptor_HasPlaceholder_ShouldBeFalse_OnlyForBooleanAndDate()
    {
        foreach (var handler in AllHandlers())
        {
            var expectsPlaceholder = handler.Type is not (CustomFieldValueType.Boolean or CustomFieldValueType.Date);
            handler.Descriptor.HasPlaceholder.Should().Be(expectsPlaceholder);
        }
    }
}
