using Core.Application.Common;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// One implementation per CustomFieldValueType member -- the extension point Wave 2
/// Step 2.1 introduces to replace the module's 18 hardcoded per-type switch
/// statements (design spec §4.2, ruling doc D25-D34). Ported from the existing
/// switch-case bodies verbatim; this is behavior-preserving extraction, not a
/// redesign -- see SCRIPE_CustomFields_Wave2_Step2.1_ValueTypeHandler_Pre_Plan_Analysis.md.
/// </summary>
public interface IValueTypeHandler
{
    /// <summary>Identity -- the enum member this handler owns.</summary>
    CustomFieldValueType Type { get; }

    /// <summary>
    /// Presentation metadata for this type -- label i18n key, badge tone,
    /// placeholder/options applicability, and edit-field kind. Not consumed
    /// by any write/read logic in this module; exists to back the
    /// frontend's admin catalog (Wave 2 Step 2.2's VALUE_TYPE_CATALOG). This
    /// member was instructed by Step 2.1's own pre-plan analysis but
    /// silently dropped from that step's delivered interface -- added here
    /// by Step 2.2 as its real first consumer. See ValueTypeDescriptor's own
    /// doc comment for the shape's origin and grounding.
    /// </summary>
    ValueTypeDescriptor Descriptor { get; }

    /// <summary>
    /// Unwraps a raw request-body value (a JsonElement or already-CLR scalar) into a
    /// plain scalar this handler's Validate/Write methods can consume. Returns
    /// (null, true) for an absent/null value; (null, false) when the JSON shape
    /// cannot possibly represent this type (array/object, or a number out of
    /// decimal's range) -- callers turn a false into a clean validation error, never
    /// an unhandled exception.
    /// </summary>
    (object? Scalar, bool WasExtractable) Parse(object? raw);

    /// <summary>
    /// True for "no value" per this handler's own type -- D32. All 5 Step 2.1
    /// implementations return the same check (null or all-whitespace string); a
    /// future non-scalar type (e.g. Wave 3.1's MultiSelect) can override this
    /// meaningfully without a breaking interface change.
    /// </summary>
    bool IsEmpty(object? scalar);

    /// <summary>
    /// Validates a parsed scalar against the owning definition and, on success,
    /// returns the value to persist (which may differ from the input -- e.g. Select
    /// trims and case-normalizes nothing, but returns the matched allowed-list
    /// string). Returns a validation Error on failure, using this handler's own
    /// localized error key.
    /// </summary>
    Result<object?> Validate(object? scalar, CustomField definition);

    /// <summary>
    /// Writes a validated scalar onto the shared typed column-set (exactly one
    /// column populated, the rest left as this handler chooses to leave them) --
    /// the shape both CustomFieldValue and EntityFieldValue share. Callers pass one
    /// bundled accessor object (<see cref="ValueColumnWriter"/>) rather than the
    /// concrete entity type so one Write implementation serves both shapes (D25's
    /// established dual-write convention). Widened by Wave 3.1 Task 2 (ruling R9)
    /// from 4 positional Action parameters to this bundled shape -- see
    /// ValueColumnWriter's own doc comment for why. Does NOT cover option-set
    /// columns (e.g. Select/MultiSelect's option id/child rows); those stay
    /// handler-external by design (R9.2).
    /// </summary>
    void Write(object? validatedScalar, ValueColumnWriter columns);

    /// <summary>
    /// Read-mode projection: given the shared typed column-set, return this type's
    /// scalar value for the API response. Column-selection half of what
    /// CustomFieldScalarExtractor did before this port. Widened by Wave 3.1 Task 2
    /// (ruling R9) from 4 positional nullable parameters to one bundled
    /// <see cref="ValueColumnReader"/> -- see its own doc comment for why.
    /// </summary>
    object? Project(ValueColumnReader columns);
}
