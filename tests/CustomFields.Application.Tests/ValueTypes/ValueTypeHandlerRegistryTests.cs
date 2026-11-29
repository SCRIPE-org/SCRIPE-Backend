using Core.Application.Common;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

public sealed class ValueTypeHandlerRegistryTests
{
    private sealed class FakeHandler : IValueTypeHandler
    {
        public FakeHandler(CustomFieldValueType type) => Type = type;

        public CustomFieldValueType Type { get; }
        public ValueTypeDescriptor Descriptor =>
            new(
                LabelKey: "customField.valueTypes.fake",
                BadgeVariant: "default",
                HasPlaceholder: true,
                HasOptions: false,
                FieldConfigType: "text"
            );

        public (object?, bool) Parse(object? raw) => (raw, true);

        public bool IsEmpty(object? scalar) => scalar is null;

        public Result<object?> Validate(object? scalar, CustomField definition) => scalar;

        public void Write(object? v, ValueColumnWriter columns) { }

        public object? Project(ValueColumnReader columns) => null;
    }

    [Fact]
    public void Get_ShouldReturnRegisteredHandler_ForItsOwnType()
    {
        var textHandler = new FakeHandler(CustomFieldValueType.Text);
        var registry = new ValueTypeHandlerRegistry(new[] { textHandler });

        registry.Get(CustomFieldValueType.Text).Should().BeSameAs(textHandler);
    }

    [Fact]
    public void Get_ShouldThrow_WhenNoHandlerRegisteredForType()
    {
        var registry = new ValueTypeHandlerRegistry(Array.Empty<IValueTypeHandler>());

        var act = () => registry.Get(CustomFieldValueType.Text);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void TryGet_ShouldReturnFalse_WhenNoHandlerRegisteredForType()
    {
        var registry = new ValueTypeHandlerRegistry(Array.Empty<IValueTypeHandler>());

        var found = registry.TryGet(CustomFieldValueType.Text, out var handler);

        found.Should().BeFalse();
        handler.Should().BeNull();
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenTwoHandlersRegisterTheSameType()
    {
        var act = () =>
            new ValueTypeHandlerRegistry(
                new[]
                {
                    new FakeHandler(CustomFieldValueType.Text),
                    new FakeHandler(CustomFieldValueType.Text),
                }
            );

        act.Should().Throw<ArgumentException>(); // ToDictionary's own duplicate-key behavior
    }
}
