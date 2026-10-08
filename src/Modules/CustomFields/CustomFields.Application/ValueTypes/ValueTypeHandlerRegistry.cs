using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Represents the ValueTypeHandlerRegistry type.
/// </summary>
public sealed class ValueTypeHandlerRegistry : IValueTypeHandlerRegistry
{
    private readonly Dictionary<CustomFieldValueType, IValueTypeHandler> _handlers;

    public ValueTypeHandlerRegistry(IEnumerable<IValueTypeHandler> handlers)
    {
        _handlers = handlers.ToDictionary(h => h.Type);
    }

    public IValueTypeHandler Get(CustomFieldValueType type) =>
        _handlers.TryGetValue(type, out var handler)
            ? handler
            : throw new InvalidOperationException($"No IValueTypeHandler registered for {type}.");

    public bool TryGet(CustomFieldValueType type, out IValueTypeHandler? handler) =>
        _handlers.TryGetValue(type, out handler);
}
