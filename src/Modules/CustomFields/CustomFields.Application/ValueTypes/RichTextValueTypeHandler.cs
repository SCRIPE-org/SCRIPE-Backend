using System.Text.Json;
using Core.Application.Common;
using Core.Application.Features.Html;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.4. Formatted prose authored in the product's own editor — a coaching note with paragraphs
/// and a bulleted list, a policy blurb with a link. The first value type in this module that stores
/// markup, and therefore the first whose write path is a sanitization decision rather than a parse.
///
/// <para>
/// STORAGE IS <c>ValueLongText</c>, the column <see cref="LongTextValueTypeHandler"/> already owns —
/// so this wave adds no column and needs no migration. That column carries no length constraint at
/// the database level (PostgreSql <c>text</c>, SqlServer <c>nvarchar(max)</c>, Oracle <c>CLOB</c>),
/// which is what makes the app-level cap in <see cref="Validate"/> the only cap there is.
/// </para>
///
/// <para>
/// THE WIRE SHAPE IS A ONE-KEY OBJECT: <c>{ "html": "&lt;p&gt;hello&lt;/p&gt;" }</c>. A BARE STRING
/// IS REFUSED, not accepted-and-sanitized, and the reason is the input-sanitization middleware rather
/// than taste. That middleware strips HTML tags out of every string in every request body except the
/// paths named in <c>InputSanitizationOptions.HtmlBearingRoutes</c>, and the entry for this route is
/// <c>values.*.html</c> — a PATH, pinned to the <c>html</c> member of a field's value object. A bare
/// string submitted at <c>values.myField</c> does not match that path, so it would arrive here
/// already stripped of every tag: accepting it would mean reporting success while storing prose whose
/// paragraphs, links and lists had been silently deleted in transit. Refusing is the only honest
/// answer, and it is what makes the carve-out load-bearing instead of decorative. (The path form also
/// matters in the other direction: a field key is validated only <c>^[a-z][a-z0-9_]*$</c>, so
/// <c>html</c> is a key any tenant admin can create, and a bare-name exemption would have handed a
/// plain Text field named <c>html</c> the same pass-through with no handler sanitizing it.)
/// </para>
///
/// <para>
/// WHAT IS STORED IS THE SANITIZED MARKUP, through
/// <see cref="HtmlAllowlistSanitizer.SanitizeRichText"/> — this type is that method's first caller.
/// It was written, tested and left callerless deliberately so the allowlist decision was made and
/// reviewed before a UI needed it; its own doc comment records what it refuses and why (no
/// <c>style</c> attribute, no <c>img</c>: inline styles let untrusted content overlay the
/// surrounding UI, and a remote image URL is a tracking beacon that fires for every viewer).
/// </para>
///
/// <para>
/// A DELIBERATE DEVIATION FROM THAT SANITIZER'S OWN SUGGESTION, recorded here so the next reader
/// does not take it for an oversight. <c>EmailSanitizationWouldChange</c> exists for
/// reject-on-change, and its comment reasons that reject-on-change "belongs where the user authored
/// the markup in an editor this product controls — the rich-text write path", i.e. exactly here. We
/// do not do it. The same comment also warns that the sanitizer NORMALISES as it parses — unclosed
/// tags get closed, attribute quoting is regularised — and is explicit that it answers "was anything
/// changed", never "was an attack attempted". Ordinary editor output changes under it, so
/// reject-on-change would refuse honest saves at a rate that has nothing to do with security. We
/// sanitize and store instead. What keeps that from being the silent rewriting that comment warns
/// about is <see cref="Project"/>: the read path returns the STORED value, so the editor shows
/// exactly what was kept the next time it loads, and the user sees the trim rather than being told
/// their input was accepted verbatim.
/// </para>
///
/// <para>
/// NO ValidatorKind AND NO OPTIONS. Ruling R8.4 kept LongText out of
/// <see cref="ValidatorKindOwnership"/>'s Text-only gate and this type stays out for the same
/// reason — a regex over markup validates the tags, not the prose — so that gate is not widened
/// here. <see cref="SelectOptionsOwnership"/> is likewise untouched: <c>HasOptions</c> is false. This
/// is not an <see cref="IEntityTargetedValueTypeHandler"/> and not an
/// <see cref="IReferenceValidatingValueTypeHandler"/>; it points at nothing.
/// </para>
/// </summary>
public sealed class RichTextValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public RichTextValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.RichText;

    /// <summary>
    /// FieldConfigType "rich-text" — a NEW member of SCRIPE-Frontend's <c>FieldConfig["type"]</c>
    /// union, and deliberately NOT that union's existing <c>"richtext"</c> member, which is where the
    /// obvious reading of "reuse a real frontend concept" leads and is wrong here. <c>"richtext"</c>
    /// is real and does render a rich-text editor, but it is drawn by GenericForm's own switch and its
    /// arm reads and writes a BARE STRING (<c>value={formData[field.name] ?? ""}</c>,
    /// <c>onChange={(value) =&gt; handleChange(field.name, value)}</c>) — the one shape this type
    /// refuses. Pointing at it would render a control that produces a value the write path 422s, on
    /// every screen where the core form draws custom fields itself rather than handing them to the
    /// CustomFields extension. Verified against generic-form.tsx directly. That is the same
    /// wrong-value-shape trap the two media types avoid by not claiming <c>"file"</c>/<c>"image"</c>,
    /// and it is a different failure from the one Percent and Duration avoid by reusing
    /// <c>"number"</c>: reuse is right when the existing control produces the right shape, and only
    /// then.
    ///
    /// <para>
    /// BadgeVariant "secondary" — the text family's tone, shared with Text, LongText, Email, Url and
    /// Phone, which is what this is: a longer piece of writing. HasPlaceholder true, following
    /// <see cref="LongTextValueTypeHandler"/>: an editor prompts an empty field the same way a
    /// textarea does. HasOptions false — see this class's own doc comment.
    /// </para>
    /// </summary>
    public ValueTypeDescriptor Descriptor => new(
        LabelKey: "customField.valueTypes.richText",
        BadgeVariant: "secondary",
        HasPlaceholder: true,
        HasOptions: false,
        FieldConfigType: "rich-text");

    /// <summary>
    /// Wire shape: <c>{ "html": "&lt;p&gt;hello&lt;/p&gt;" }</c>.
    ///
    /// <para>
    /// Does NOT delegate to <see cref="ValueTypeParsing.ExtractScalar"/>, for the reason every
    /// object-valued handler since Currency has not: that helper fails closed on
    /// <see cref="JsonValueKind.Object"/> by design. Structured after
    /// <see cref="EntityReferenceValueTypeHandler.Parse"/> — same ordering, same
    /// <see cref="TryReadStringProperty"/> helper shape, same direct-CLR passthrough for tests and
    /// in-process callers.
    /// </para>
    ///
    /// <para>
    /// WHAT IS REFUSED, i.e. returns <c>WasExtractable: false</c>: a bare string (see this class's
    /// own doc comment — the middleware would have stripped it, so accepting it would store
    /// mutilated prose and report success), a number, a bool, an array, and an object whose
    /// <c>html</c> is present but is not a string. All of those surface to the caller as this
    /// module's existing <c>customFields.values.unsupportedType</c> refusal, which the save handler
    /// raises for any non-extractable parse; the more specific
    /// <c>customFields.values.richTextInvalidShape</c> belongs to <see cref="Validate"/>, which is
    /// reached only with a scalar this method produced.
    /// </para>
    ///
    /// <para>
    /// AN OBJECT WITH NO <c>html</c> MEMBER PARSES SUCCESSFULLY as an empty value, not as a shape
    /// error — the same reading <see cref="TryReadStringProperty"/> gives an absent property
    /// everywhere else in this module. It then reads as empty, which clears the field, and a required
    /// field still fails its own required check in the save handler.
    /// </para>
    /// </summary>
    public (object? Scalar, bool WasExtractable) Parse(object? raw)
    {
        if (raw is null)
        {
            return (null, true);
        }

        if (raw is RichTextInput direct)
        {
            return (direct, true);
        }

        if (raw is not JsonElement element)
        {
            // Some other CLR shape entirely -- a bare string or number, the way a scalar type would
            // receive it. This type has no single-scalar wire shape, so it can never be valid.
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

        if (!TryReadStringProperty(element, "html", out var html))
        {
            return (null, false);
        }

        return (new RichTextInput(html), true);
    }

    /// <summary>
    /// Reads the one optional string property. Absent, null and JSON-null all yield null with
    /// success — an empty submission is the save handler's business (clear the field, or fail the
    /// required check), not Parse's. Any other JSON kind fails the WHOLE payload closed rather than
    /// being coerced into a string that would then be rejected late with a misleading message.
    /// Mirrors <see cref="EntityReferenceValueTypeHandler"/>'s own helper of the same name; the two
    /// are deliberately separate copies rather than a shared utility, since each handler owns the
    /// parse of its own wire shape.
    /// </summary>
    private static bool TryReadStringProperty(JsonElement element, string name, out string? value)
    {
        value = null;

        if (!element.TryGetProperty(name, out var property)
            || property.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return true;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString();
        return true;
    }

    /// <summary>
    /// Empty when there is no markup to store. Whitespace counts as empty, matching
    /// <see cref="LongTextValueTypeHandler.IsEmpty"/> — a field the user cleared should read as
    /// cleared, and an editor that leaves a stray newline behind has not stored a value.
    ///
    /// <para>
    /// A NON-EMPTY STRING OF EMPTY MARKUP (<c>&lt;p&gt;&lt;/p&gt;</c>) IS NOT EMPTY HERE, and that is
    /// intentional: deciding whether markup renders to nothing means parsing it, which is
    /// <see cref="Validate"/>'s bounded work and not a question this cheap check should be answering
    /// on every field of every save.
    /// </para>
    ///
    /// <para>
    /// An unrecognized non-null shape is treated as NOT empty, defensively, so
    /// <see cref="Validate"/> gets to refuse it explicitly instead of this method waving it through
    /// as "nothing to save" — the same posture
    /// <see cref="EntityReferenceValueTypeHandler.IsEmpty"/> takes.
    /// </para>
    /// </summary>
    public bool IsEmpty(object? scalar)
    {
        if (scalar is null)
        {
            return true;
        }

        if (scalar is not RichTextInput input)
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(input.Html);
    }

    /// <summary>
    /// Caps the RAW markup, then sanitizes it. Returns the sanitized HTML as a plain string, which is
    /// exactly what <see cref="Write"/> persists — like <see cref="LongTextValueTypeHandler"/> and
    /// unlike the two-piece types, the validated form IS the storable scalar, so there is no second
    /// shape to reassemble. The object envelope is a WIRE concern only and lives in
    /// <see cref="Parse"/> and <see cref="Project"/>.
    ///
    /// <para>
    /// THE CAP IS ON THE RAW INPUT AND RUNS BEFORE THE SANITIZER, WHICH IS THE WHOLE POINT OF ITS
    /// PLACEMENT. <see cref="HtmlAllowlistSanitizer.SanitizeRichText"/> runs a real HTML parser, and
    /// handing an unbounded body to a parser is the denial-of-service; the cap is the mitigation, so
    /// capping the OUTPUT instead would mean doing all the expensive work first and then declining to
    /// keep it. Measuring the raw input also makes the limit something a client can predict, since
    /// sanitizing shrinks the string by an amount that depends on what the allowlist trimmed.
    /// </para>
    ///
    /// <para>
    /// 50,000 characters, five times <see cref="LongTextValueTypeHandler"/>'s 10,000-character cap on
    /// the same column, because markup is a large constant factor over the prose inside it — a
    /// paragraph of text carries tags, and the user's mental budget is the words, not the bytes. Like
    /// that cap it is enforced here rather than left to the database: <c>ValueLongText</c> has no
    /// length constraint on any provider, and the calling handler catches only UNIQUE violations, so
    /// an over-length value would otherwise surface as a 500. Also a character count that is exact on
    /// all three providers for the reason LongText's comment sets out for its own: Oracle measures
    /// CLOB in characters regardless of NLS_LENGTH_SEMANTICS.
    /// </para>
    ///
    /// <para>
    /// The unrecognized-shape refusal is only reachable if a caller invokes Validate without
    /// <see cref="Parse"/> first (a shape Parse never produces). It fails closed with its own message
    /// rather than treating the value as blank, so a mis-wired caller is told what is wrong instead of
    /// silently clearing a field.
    /// </para>
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        if (scalar is not RichTextInput input)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.richTextInvalidShape", new { key = definition.Key }]);
        }

        var html = input.Html;

        if (html is not null && html.Length > MaxRichTextLength)
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l["customFields.values.richTextTooLong",
                    new { key = definition.Key, max = MaxRichTextLength }]);
        }

        return HtmlAllowlistSanitizer.SanitizeRichText(html);
    }

    private const int MaxRichTextLength = 50_000;

    /// <summary>
    /// Writes <c>ValueLongText</c> and explicitly nulls every other column, including
    /// <c>ValueCurrencyCode</c> and the Wave 4 target pair that
    /// <see cref="LongTextValueTypeHandler.Write"/> — written before those three columns existed —
    /// does not touch. Keeps D25's "exactly one column populated per row" invariant explicit rather
    /// than incidental for this type, which is the only form that invariant can take on a row whose
    /// definition may have been a reference type before it was converted.
    /// </summary>
    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        columns.SetValueText(null);
        columns.SetValueNumber(null);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(validatedScalar as string);
        columns.SetValueCurrencyCode(null);
        columns.SetValueTargetEntityTypeKey(null);
        columns.SetValueTargetEntityId(null);
    }

    /// <summary>
    /// Returns the stored markup in the same one-key envelope the write side accepts, so a client
    /// reads back the shape it submitted and the editor can be handed <c>value.html</c> without
    /// knowing which of the twenty-two value types it is looking at.
    ///
    /// <para>
    /// AND IT RETURNS WHAT IS STORED, VERBATIM — which is the load-bearing half of this type's
    /// decision not to reject on sanitizer change. Returning the sanitized-and-stored markup is what
    /// lets a user see, the next time the field loads, exactly what was kept; a read path that
    /// re-sanitized or prettified would put the product back in the position of telling someone their
    /// input was accepted as typed when it was not.
    /// </para>
    ///
    /// <para>
    /// A blank column projects as null rather than as an envelope around an empty string: null is
    /// what "this field was never filled in" looks like everywhere else in this module, and wrapping
    /// nothing would make an untouched field indistinguishable from one deliberately emptied.
    /// </para>
    /// </summary>
    public object? Project(ValueColumnReader columns) =>
        string.IsNullOrEmpty(columns.ValueLongText)
            ? null
            : new RichTextProjection(columns.ValueLongText);
}

/// <summary>
/// Wave 3.4. The parsed-but-not-yet-sanitized rich-text payload: the markup exactly as submitted.
/// Mirrors <see cref="EntityReferenceInput"/>'s shape and role — a named type rather than a bare
/// string precisely so that a bare string cannot be mistaken for a valid rich-text value anywhere in
/// this handler, which is the distinction the whole type turns on.
/// </summary>
/// <param name="Html">
/// Markup as submitted. UNSANITIZED and untrusted at this stage: sanitizing is a validation step with
/// a length cap in front of it, not a parsing step, for the reasons
/// <see cref="RichTextValueTypeHandler.Validate"/> gives.
/// </param>
public sealed record RichTextInput(string? Html);

/// <summary>
/// Wave 3.4. What a READ hands back for a rich-text value: the stored, already-sanitized markup in
/// the same one-key envelope the write side accepts. Separate from <see cref="RichTextInput"/> for
/// the same reason <see cref="EntityReferenceProjection"/> is separate from
/// <see cref="EntityReferenceInput"/> — the two shapes are equal today and carry opposite guarantees,
/// and conflating them would make "is this markup sanitized yet" a question you answer by tracing the
/// call site.
/// </summary>
/// <param name="Html">The stored markup, already through the allowlist. Safe to render.</param>
public sealed record RichTextProjection(string Html);
