using System.Text.Json;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Moved verbatim from SaveEntityCustomFieldValuesCommandHandler.ExtractScalar
/// (Wave 2 Step 2.1) -- shared JSON-unwrapping every IValueTypeHandler.Parse
/// delegates to. Never throws: WasExtractable = false signals a JSON shape that
/// can't be any scalar type (array/object, or a number out of decimal's range),
/// which callers turn into a clean Error.Validation instead of an unhandled
/// exception reaching the global exception handler.
/// </summary>
public static class ValueTypeParsing
{
    public static (object? Scalar, bool WasExtractable) ExtractScalar(object? raw)
    {
        if (raw is null)
        {
            return (null, true);
        }

        if (raw is JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Null:
                case JsonValueKind.Undefined:
                    return (null, true);
                case JsonValueKind.String:
                    return (element.GetString(), true);
                case JsonValueKind.Number:
                    return element.TryGetDecimal(out var number) ? (number, true) : (null, false);
                case JsonValueKind.True:
                    return (true, true);
                case JsonValueKind.False:
                    return (false, true);
                default:
                    return (null, false);
            }
        }

        return (raw, true);
    }
}
