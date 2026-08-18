using System.Text.Json;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Moved verbatim from SaveEntityCustomFieldValuesCommandHandler.ExtractScalar
/// (Wave 2 Step 2.1) -- shared JSON-unwrapping every IValueTypeHandler.Parse
/// delegates to. Never throws: WasExtractable = false signals a JSON shape that
/// can't be any scalar type (array/object, or a number out of decimal's range),
/// which callers turn into a clean Error.Validation instead of an unhandled
/// exception reaching the global exception handler.
///
/// Deliberately left untouched by Wave 3.1 Task 4 (ruling R9.3, pre-plan
/// analysis §1.3/R9): the `default: return (null, false)` fail-closed guard
/// for JsonValueKind.Array/Object is intentional and shared by all five
/// scalar handlers (Text, Number, Boolean, Date, Select) -- widening it to
/// accept arrays would silently let an array payload through to, say, a Text
/// field, where it would then be ToString()-ed into "System.Text.Json.JsonElement"
/// or similar nonsense instead of failing loudly. Wave 3.1's MultiSelect is
/// the first array-shaped value type this module will have; per R9.3,
/// MultiSelectValueTypeHandler.Parse (Task 8) must NOT delegate to
/// ExtractScalar the way every scalar handler's Parse does today. Task 4
/// chose NOT to add an array-aware sibling function here alongside
/// ExtractScalar: the exact shape MultiSelect's Parse should return (a raw
/// string list? something already resolved against FieldOption?) is coupled
/// to R9.2's shared option-resolution helper and R5's label-serialisation
/// design, neither of which exists yet -- inventing a generic "extract array"
/// utility ahead of that would be guessing at a shape not yet designed (the
/// same failure mode Step 1.1's own precedent warned against for schema
/// choices made ahead of real consumers). Instead, MultiSelectValueTypeHandler
/// .Parse is expected to branch on `raw is JsonElement { ValueKind:
/// JsonValueKind.Array }` itself and do its own array-to-selection parsing
/// entirely inside that one handler file -- Task 8 adds a handler and
/// nothing else here. `Parse`'s signature already supports this with no
/// change (R9.3: "Parse needs no signature change"), and the caller already
/// dispatches per-handler (SaveEntityCustomFieldValuesCommandHandler.Handle
/// calls `handler.Parse(raw)`, not a shared ExtractScalar-style gate), so
/// nothing upstream of the handler blocks an array payload from reaching it.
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
