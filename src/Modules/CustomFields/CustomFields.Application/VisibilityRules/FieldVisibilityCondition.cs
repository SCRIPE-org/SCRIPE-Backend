using System.Text.Json;

namespace CustomFields.Application.VisibilityRules;

/// <summary>
/// A validated visibility condition: operand field key, comparison operator, and comparand value.
/// </summary>
/// <param name="FieldKey">The custom field key whose value is evaluated.</param>
/// <param name="Operator">The comparison operator to apply.</param>
/// <param name="Value">The comparand value, or null for zero-arity operators like IsEmpty.</param>
/// <summary>
/// Represents the FieldVisibilityCondition type.
/// </summary>
public sealed record FieldVisibilityCondition(
    string FieldKey,
    FieldVisibilityOperator Operator,
    JsonElement? Value
);

/// <summary>
/// Supported comparison operators for conditional field visibility rules.
/// Evaluated deterministically across records.
/// </summary>
public enum FieldVisibilityOperator
{
    /// <summary>Operand equals the comparand. Case-insensitive for strings.</summary>
    Equals = 0,

    /// <summary>Operand does not equal the comparand.</summary>
    NotEquals = 1,

    /// <summary>Operand has no value. Takes no comparand.</summary>
    IsEmpty = 2,

    /// <summary>Operand has a non-empty value. Takes no comparand.</summary>
    IsNotEmpty = 3,

    /// <summary>Operand matches at least one item in the comparand array.</summary>
    In = 4,

    /// <summary>Operand matches no items in the comparand array.</summary>
    NotIn = 5,

    /// <summary>Operand is strictly greater than the comparand (numeric or date).</summary>
    GreaterThan = 6,

    /// <summary>Operand is strictly less than the comparand (numeric or date).</summary>
    LessThan = 7,
}
