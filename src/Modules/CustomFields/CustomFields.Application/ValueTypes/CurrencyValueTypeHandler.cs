using System.Globalization;
using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.3 Backend Task A (pre-plan analysis rulings R1/R2). Currency is a
/// two-piece value -- an amount plus its ISO 4217 currency code -- structured
/// after <see cref="DateTimeValueTypeHandler"/>'s own two-piece precedent
/// (instant + IANA zone id) rather than any single-column scalar handler:
/// neither piece is meaningful alone, so both Parse's wire shape and
/// IsEmpty's "nothing to save" check follow that handler's shape, not
/// Percent/Rating's single-ValueNumber shape.
///
/// STORAGE (R1): the amount is a plain <c>decimal</c> in <c>ValueNumber</c>
/// (already <c>decimal(18,6)</c>) -- NOT minor units. The design spec
/// (Value_Type_System_Design.md:248) says "minor-units integer + currency
/// code. Never float", but this codebase's own load-bearing billing code
/// uniformly stores <c>decimal</c> amounts (Entitlements' <c>EditionPrice</c>,
/// <c>PaymentTransaction</c>, <c>Invoice</c>/<c>InvoiceLineItem</c>, the
/// Marketplace commission entities), and
/// <c>CatalogPricing.Domain.PricingEngine.CurrencyPrecision</c> states the
/// policy outright: "decimal + explicit ISO currency, deterministic
/// rounding". Minor units appear only at the Stripe API boundary
/// (<c>Core.Application.Helpers.CurrencyHelper.ToSmallestUnit</c>), never in
/// domain storage. "Never float" is still honoured -- <c>decimal</c> is not a
/// float; introducing minor-units storage here would create a second,
/// inconsistent monetary convention in a codebase that deliberately has one.
/// No rounding/truncation is applied by this handler -- the amount is
/// persisted exactly as parsed, same as <see cref="NumberValueTypeHandler"/>.
///
/// STORAGE (R2): the currency code is a NEW nullable <c>ValueCurrencyCode</c>
/// column on BOTH <see cref="EntityFieldValue"/> and
/// <see cref="CustomFieldValue"/> (<c>HasMaxLength(3)</c>) -- both tables,
/// not just EntityFieldValue, because the read cutover is off in every
/// environment, so CustomFieldValue remains the live read source everywhere.
/// Unlike Phone (Wave 3.2 R3), the unit cannot be derived after the fact: a
/// stored <c>100.00</c> is meaningless without knowing which currency it is
/// in, so (unlike Phone's rejected region column) this column earns its
/// migration.
///
/// VALIDATION: shape-only -- exactly three uppercase ASCII letters, following
/// <c>CurrencyPrecision.ValidateCurrencyCode</c>'s precedent (same check,
/// re-implemented directly in <see cref="IsValidCurrencyCode"/> rather than
/// referenced, since CustomFields.Application must not depend on
/// CatalogPricing.Domain -- a cross-module reference this codebase's
/// architecture forbids). No normalization/uppercasing is applied: like its
/// precedent, a lowercase or mixed-case submission is rejected outright, not
/// silently coerced. <c>CountryCurrencyMap</c> (country-to-currency,
/// signup-UX-only, ~30 entries, USD fallback for unknown input) and
/// <c>Core.Domain.Enums.Currency</c> (15 members, scoped to subscription
/// pricing) are both deliberately NOT used as a currency registry -- a
/// tenant's own field may legitimately hold any of ~180 ISO 4217 codes, and
/// no authoritative full list exists anywhere in this repo to validate
/// against; none is invented here.
///
/// IS-EMPTY RULING: "empty" means BOTH the amount and the code are missing --
/// mirroring <see cref="DateTimeValueTypeHandler.IsEmpty"/>'s own ruling for
/// its own two-piece value exactly, for the same reason. An amount with no
/// code (or a code with no amount) is a HALF-blank submission, not "nothing
/// to save": this module's own rule is that Validate is never called when
/// IsEmpty returns true, so treating a half-blank submission as empty would
/// silently skip Validate and let a genuinely-entered (but incomplete, and
/// therefore meaningless per R2's own justification for this column) amount
/// or code through with no error. Only a fully-blank submission short-
/// circuits here; anything else falls through to Validate, which requires
/// both pieces and rejects a half-blank submission explicitly and loudly.
/// </summary>
public sealed class CurrencyValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public CurrencyValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Currency;

    /// <summary>
    /// FieldConfigType "number" -- deliberately REUSED from
    /// <see cref="NumberValueTypeHandler"/>'s own Descriptor (same "reuse a
    /// real frontend concept, don't invent one" precedent Percent's own doc
    /// comment already follows for the identical reason), NOT a new
    /// "currency" concept: SCRIPE-Frontend's generic-form.tsx FieldConfig
    /// ["type"] union has no "currency" member (verified directly against
    /// that file), and this backend-only task must not invent one -- that
    /// would be exactly the "declared but unimplemented" trap the pre-plan
    /// analysis's own R6 flags for "time"/"color", just in the opposite
    /// direction (backend declaring a type nothing renders, rather than
    /// backend ignoring a type that already exists). Currency's amount input
    /// renders through the same numeric control Number/Percent already use;
    /// how the frontend collects the currency-code companion value is an
    /// open decision left to this wave's own Frontend batch (a real, not-
    /// yet-designed UI choice), the same way DateTime's own Descriptor left
    /// the timezone-picker's concrete UI to a later frontend task while still
    /// reusing an existing "datetime" FieldConfigType for its own primary
    /// value. HasPlaceholder: true -- the amount is a typed numeric input,
    /// same placeholder concept as Number/Percent. BadgeVariant "info"
    /// reused from Number/Percent/Rating -- same plain-numeric-scalar family;
    /// badge variants are not required to be unique.
    /// </summary>
    public ValueTypeDescriptor Descriptor => new(
        LabelKey: "customField.valueTypes.currency",
        BadgeVariant: "info",
        HasPlaceholder: true,
        HasOptions: false,
        FieldConfigType: "number");

    /// <summary>
    /// Currency's wire payload carries two pieces of information -- the
    /// amount and the currency code -- so, per the same reasoning
    /// <see cref="DateTimeValueTypeHandler.Parse"/>'s own doc comment gives
    /// for its own object payload, this handler does NOT delegate to
    /// <see cref="ValueTypeParsing.ExtractScalar"/>: that helper fails closed
    /// on <c>JsonValueKind.Object</c> by design, and a two-piece value has no
    /// single-scalar wire shape to extract in the first place.
    ///
    /// Chosen shape: <c>{ "amount": &lt;number&gt;, "currencyCode":
    /// &lt;code&gt; }</c> -- a JSON object with an "amount" property (unwrapped
    /// via <see cref="ValueTypeParsing.ExtractScalar"/>, reused not
    /// re-implemented, since it is itself a plain scalar once isolated from
    /// the envelope object) and a "currencyCode" string property.
    /// "currencyCode" is not invented for this handler: it mirrors this
    /// codebase's own established name for the concept
    /// (<c>PricingRequest.CurrencyCode</c>,
    /// <c>CatalogPricing.Domain.PricingEngine</c>), the same "reuse an
    /// existing request-field name" convention DateTime's own "timeZoneId"
    /// followed for its own companion property.
    ///
    /// Direct CLR construction (tests, in-process callers) is accepted as a
    /// <see cref="CurrencyInput"/> passed straight through, the same
    /// convention DateTime's Parse already documents for its own
    /// <see cref="DateTimeZoneInput"/>.
    /// </summary>
    public (object? Scalar, bool WasExtractable) Parse(object? raw)
    {
        if (raw is null)
        {
            return (null, true);
        }

        if (raw is CurrencyInput direct)
        {
            return (direct, true);
        }

        if (raw is not JsonElement element)
        {
            // Some other CLR shape entirely (e.g. a bare string/number the
            // way a scalar type would receive it) -- Currency has no
            // single-scalar wire shape, so this can never be a valid payload.
            return (null, false);
        }

        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return (null, true);
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return (null, false);
        }

        var (amount, amountExtractable) = element.TryGetProperty("amount", out var amountElement)
            ? ValueTypeParsing.ExtractScalar(amountElement)
            : (null, true);
        if (!amountExtractable)
        {
            return (null, false);
        }

        if (!element.TryGetProperty("currencyCode", out var codeElement)
            || codeElement.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return (new CurrencyInput(amount, null), true);
        }

        if (codeElement.ValueKind != JsonValueKind.String)
        {
            // A non-string currencyCode can never be a valid ISO 4217 code --
            // fail closed the same way ExtractScalar fails closed on a shape
            // it cannot represent, rather than coercing a JSON number/object
            // into nonsense and letting Validate reject it late.
            return (null, false);
        }

        return (new CurrencyInput(amount, codeElement.GetString()), true);
    }

    /// <summary>
    /// "Empty" means BOTH pieces are missing -- see this class's own doc
    /// comment for the full reasoning (mirrors
    /// <see cref="DateTimeValueTypeHandler.IsEmpty"/> exactly).
    /// </summary>
    public bool IsEmpty(object? scalar)
    {
        if (scalar is null)
        {
            return true;
        }

        if (scalar is not CurrencyInput input)
        {
            // Parse never returns any other non-null shape for this type --
            // treat defensively as not-empty so Validate gets the chance to
            // reject it explicitly instead of this method silently waving an
            // unrecognized shape through as "nothing to save".
            return false;
        }

        var amountMissing = input.Amount is null || (input.Amount is string s && string.IsNullOrWhiteSpace(s));
        var codeMissing = string.IsNullOrWhiteSpace(input.CurrencyCode);
        return amountMissing && codeMissing;
    }

    /// <summary>
    /// Two independent checks, both required once IsEmpty has let a scalar
    /// through: (1) the amount parses as a decimal at all (identical shape to
    /// <see cref="NumberValueTypeHandler.Validate"/>'s own first check); (2)
    /// the currency code is present and shape-valid -- exactly three
    /// uppercase ASCII letters, via <see cref="IsValidCurrencyCode"/>. Either
    /// piece missing or invalid fails the whole value, per R2's own
    /// reasoning: an amount without a unit (or a code without an amount) is
    /// meaningless, not partially valid.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var input = scalar as CurrencyInput ?? new CurrencyInput(null, null);

        if (!TryToDecimal(input.Amount, out var amount))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.currencyAmountExpected", new { key = definition.Key }]);
        }

        if (!IsValidCurrencyCode(input.CurrencyCode))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.currencyCodeInvalid", new { key = definition.Key }]);
        }

        return (object?)new CurrencyValue(amount, input.CurrencyCode);
    }

    /// <summary>
    /// Writes both ValueNumber (the amount) and ValueCurrencyCode together,
    /// always as one unit -- Validate never returns a CurrencyValue with one
    /// populated and the other missing, so these two columns can never drift
    /// apart for a row this handler writes. Nulls every other column, same
    /// "exactly one Value* column-PAIR populated per row" invariant
    /// DateTimeValueTypeHandler.Write documents for its own two-column pair.
    /// </summary>
    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        var value = validatedScalar as CurrencyValue;
        columns.SetValueText(null);
        columns.SetValueNumber(value?.Amount);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(null);
        columns.SetValueCurrencyCode(value?.CurrencyCode);
    }

    /// <summary>
    /// Returns both columns verbatim as one <see cref="CurrencyValue"/>
    /// rather than synthesizing or hiding anything -- same honesty principle
    /// <see cref="DateTimeValueTypeHandler.Project"/> documents for its own
    /// pair: if the two columns were ever found out of sync (only reachable
    /// via a data-integrity bug elsewhere, not any code path in this
    /// handler), the caller sees that mismatch honestly instead of this
    /// method silently papering over it.
    /// </summary>
    public object? Project(ValueColumnReader columns) =>
        columns.ValueNumber is { } amount
            ? new CurrencyValue(amount, columns.ValueCurrencyCode)
            : null;

    /// <summary>
    /// Byte-for-byte the same shape as <see cref="NumberValueTypeHandler"/>'s
    /// own private <c>TryToDecimal</c> (and Percent/Rating's own copies) --
    /// deliberately DUPLICATED rather than made shareable, same reasoning
    /// those two handlers' own doc comments give: NumberValueTypeHandler.cs
    /// sits outside this task's file ownership ("do not touch other
    /// handlers"), and introducing a new shared static helper for four
    /// callers would itself be new backend infrastructure outside this
    /// task's scope.
    /// </summary>
    private static bool TryToDecimal(object? scalar, out decimal value)
    {
        switch (scalar)
        {
            case decimal d: value = d; return true;
            case double db: value = (decimal)db; return true;
            case int i: value = i; return true;
            case string s when decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed):
                value = parsed; return true;
            default: value = default; return false;
        }
    }

    /// <summary>
    /// ISO 4217 alpha-3 grammar, re-implemented directly rather than calling
    /// <c>CatalogPricing.Domain.PricingEngine.CurrencyPrecision.ValidateCurrencyCode</c>
    /// -- CustomFields.Application must not depend on CatalogPricing.Domain
    /// (no cross-module reference), so this is the same check, duplicated on
    /// purpose. Exactly three characters, all ASCII 'A'-'Z' -- no
    /// normalization, no trimming, no case-insensitivity: a lowercase or
    /// padded submission is rejected outright, matching the precedent's own
    /// "either an exact, valid alpha-3 code or the value is rejected at
    /// construction" rule exactly.
    /// </summary>
    private static bool IsValidCurrencyCode(string? candidate) =>
        candidate is { Length: 3 } && candidate[0] is >= 'A' and <= 'Z'
            && candidate[1] is >= 'A' and <= 'Z'
            && candidate[2] is >= 'A' and <= 'Z';
}

/// <summary>
/// Wave 3.3 Backend Task A. The parsed-but-not-yet-validated payload for a
/// Currency value: the raw amount scalar (whatever shape
/// <see cref="ValueTypeParsing.ExtractScalar"/> would hand back for a bare
/// scalar -- string/decimal/bool/null) paired with the raw currency code
/// string exactly as submitted. Neither piece is validated until
/// <see cref="CurrencyValueTypeHandler.Validate"/> runs. Mirrors
/// <see cref="DateTimeZoneInput"/>'s own shape for its own two-piece value.
/// </summary>
public sealed record CurrencyInput(object? Amount, string? CurrencyCode);

/// <summary>
/// The validated (amount, currency code) pair persisted by
/// <see cref="CurrencyValueTypeHandler.Write"/> and reassembled by
/// <see cref="CurrencyValueTypeHandler.Project"/>. CurrencyCode is typed
/// nullable only because Project reuses this same shape to hand back
/// whatever the two columns actually contain -- for any row this handler
/// itself ever wrote, both are always populated together (see Write's own
/// doc comment); Validate itself never returns this type with one piece set
/// and the other missing. Mirrors <see cref="DateTimeZoneValue"/>'s own
/// shape and its own reasoning for the same nullable-companion pattern.
/// </summary>
public sealed record CurrencyValue(decimal Amount, string? CurrencyCode);
