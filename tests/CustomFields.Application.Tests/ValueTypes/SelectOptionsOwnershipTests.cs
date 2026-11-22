using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Direct unit coverage for <see cref="SelectOptionsOwnership"/> (Wave 3.1
/// Task 4, ruling R9.5, pre-plan analysis §1.3/R9). Before this task,
/// <c>OwnsOptions</c> was <c>handler is SelectValueTypeHandler</c> -- a
/// concrete-class identity test that rejected every options-owning type
/// except Select by construction, so a MultiSelect definition (Wave 3.1 Task
/// 8) would have been rejected at creation by <c>ValidateOptionsOwnership</c>
/// with "customFields.optionsNotAllowed" before MultiSelect's own handler
/// ever ran. The fix replaces the identity test with a CAPABILITY signal:
/// <c>handler.Descriptor.HasOptions</c>.
///
/// <see cref="CustomFieldOptionsOwnershipDriftTests"/>
/// (Commands/CustomFieldOptionsOwnershipDriftTests.cs) already pins
/// Create/Update's shared behavior end-to-end for the five REAL handlers
/// registered today (all still Select-or-not, since Task 8 has not landed
/// MultiSelect yet) -- that alone cannot distinguish "recognizes Select by
/// identity" from "recognizes Select because its Descriptor says so", since
/// both formulations agree on every handler that exists today. This file
/// closes that gap with a fake handler whose Descriptor.HasOptions is
/// independently configurable and whose CustomFieldValueType is deliberately
/// NOT Select, proving the fix is genuinely capability-driven rather than a
/// second identity test in disguise -- and, in the same fixture shape,
/// proving the fix does not open a hole: a fake handler that plainly
/// declares HasOptions: false is still rejected.
/// </summary>
public sealed class SelectOptionsOwnershipTests
{
    /// <summary>
    /// Stands in for a future options-owning type (Task 8's MultiSelect
    /// shape: HasOptions: true on a value type that is not Select).
    /// HasOptions is a constructor parameter, not hardcoded, so the same
    /// fake proves both directions -- capability granted and capability
    /// withheld -- without two near-duplicate classes.
    /// </summary>
    private sealed class FakeHandler : IValueTypeHandler
    {
        public FakeHandler(CustomFieldValueType type, bool hasOptions)
        {
            Type = type;
            Descriptor = new ValueTypeDescriptor(
                LabelKey: "customField.valueTypes.fake",
                BadgeVariant: "default",
                HasPlaceholder: true,
                HasOptions: hasOptions,
                FieldConfigType: "text"
            );
        }

        public CustomFieldValueType Type { get; }
        public ValueTypeDescriptor Descriptor { get; }

        public (object?, bool) Parse(object? raw) => (raw, true);

        public bool IsEmpty(object? scalar) => scalar is null;

        public Result<object?> Validate(object? scalar, CustomField definition) => scalar;

        public void Write(object? validatedScalar, ValueColumnWriter columns) { }

        public object? Project(ValueColumnReader columns) => null;
    }

    private static ILocalizer BuildLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l["customFields.optionsRequired"].Returns("Options are required.");
        l["customFields.optionsNotAllowed"].Returns("Options are not allowed.");
        return l;
    }

    [Fact]
    public void OwnsOptions_ShouldBeTrue_ForANonSelectType_WhenItsDescriptorDeclaresHasOptions()
    {
        // The core proof the fix is CAPABILITY-driven: CustomFieldValueType.Number
        // is not Select, yet a handler registered for it that declares
        // HasOptions: true is recognized as options-owning. Before this task's
        // fix (`handler is SelectValueTypeHandler`), this would have returned
        // false regardless of Descriptor -- exactly the shape that blocked
        // every MultiSelect definition at creation.
        var fakeHandler = new FakeHandler(CustomFieldValueType.Number, hasOptions: true);
        var registry = new ValueTypeHandlerRegistry(new IValueTypeHandler[] { fakeHandler });

        registry.OwnsOptions(CustomFieldValueType.Number).Should().BeTrue();
    }

    [Fact]
    public void OwnsOptions_ShouldStayFalse_ForANonOptionsType_EvenAfterTheCapabilityFix()
    {
        // The other half of the same proof, so the fix does not open a hole
        // while closing one: a handler that plainly declares
        // HasOptions: false is still rejected -- a type gains
        // options-ownership only by explicitly declaring it on its own
        // Descriptor, never as a side effect of the capability-driven rewrite.
        var fakeHandler = new FakeHandler(CustomFieldValueType.Number, hasOptions: false);
        var registry = new ValueTypeHandlerRegistry(new IValueTypeHandler[] { fakeHandler });

        registry.OwnsOptions(CustomFieldValueType.Number).Should().BeFalse();
    }

    [Fact]
    public void OwnsOptions_ShouldReturnFalse_ForATypeWithNoRegisteredHandler()
    {
        // Unchanged "degrade gracefully, don't 500" posture -- pinned again
        // here since this method's body changed.
        var registry = new ValueTypeHandlerRegistry(Array.Empty<IValueTypeHandler>());

        registry.OwnsOptions(CustomFieldValueType.Text).Should().BeFalse();
    }

    [Fact]
    public void ValidateOptionsOwnership_ShouldRejectOptions_ForANonOptionsType_RegardlessOfConcreteType()
    {
        var l = BuildLocalizer();
        var fakeHandler = new FakeHandler(CustomFieldValueType.Number, hasOptions: false);
        var registry = new ValueTypeHandlerRegistry(new IValueTypeHandler[] { fakeHandler });

        var error = registry.ValidateOptionsOwnership(CustomFieldValueType.Number, "a\nb", l);

        error.Should().NotBeNull();
        error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void ValidateOptionsOwnership_ShouldRequireOptions_ForAnOptionsOwningType_RegardlessOfConcreteType()
    {
        // Same proof from the opposite direction: a fake, non-Select type
        // that declares HasOptions: true (Task 8's MultiSelect shape) is
        // held to the SAME "must carry Options" rule Select is held to
        // today -- ValidateOptionsOwnership no longer special-cases Select
        // by identity, only by capability.
        var l = BuildLocalizer();
        var fakeHandler = new FakeHandler(CustomFieldValueType.Number, hasOptions: true);
        var registry = new ValueTypeHandlerRegistry(new IValueTypeHandler[] { fakeHandler });

        var error = registry.ValidateOptionsOwnership(CustomFieldValueType.Number, null, l);

        error.Should().NotBeNull();
        error!.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public void ValidateOptionsOwnership_ShouldAccept_WhenAnOptionsOwningTypeCarriesOptions()
    {
        var l = BuildLocalizer();
        var fakeHandler = new FakeHandler(CustomFieldValueType.Number, hasOptions: true);
        var registry = new ValueTypeHandlerRegistry(new IValueTypeHandler[] { fakeHandler });

        var error = registry.ValidateOptionsOwnership(
            CustomFieldValueType.Number,
            "Small\nMedium",
            l
        );

        error.Should().BeNull();
    }

    [Fact]
    public void ValidateOptionsOwnership_ShouldAccept_WhenANonOptionsTypeCarriesNoOptions()
    {
        var l = BuildLocalizer();
        var fakeHandler = new FakeHandler(CustomFieldValueType.Number, hasOptions: false);
        var registry = new ValueTypeHandlerRegistry(new IValueTypeHandler[] { fakeHandler });

        var error = registry.ValidateOptionsOwnership(CustomFieldValueType.Number, null, l);

        error.Should().BeNull();
    }
}
