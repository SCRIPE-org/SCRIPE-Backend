using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Represents the IValueTypeHandlerRegistry type.
/// </summary>
public interface IValueTypeHandlerRegistry
{
    /// <summary>Throws InvalidOperationException if no handler is registered for
    /// this type -- every CustomFieldValueType member must have exactly one handler,
    /// so a miss here is a genuine configuration bug, not a runtime-reachable state
    /// for any value currently in this enum.</summary>
    IValueTypeHandler Get(CustomFieldValueType type);

    /// <summary>Non-throwing lookup, for the one real Step 2.4-adjacent case this
    /// step DOES need to handle safely: a stored ValueType that is technically valid
    /// today but whose handler registration was somehow removed -- mirrors the
    /// existing `default:` defensive branches this plan's ports are replacing.</summary>
    bool TryGet(CustomFieldValueType type, out IValueTypeHandler? handler);
}
