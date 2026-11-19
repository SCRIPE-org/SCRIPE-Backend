using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Core.Application.Common;
using Core.Application.Features.Html;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.4. <see cref="RichTextValueTypeHandler"/>'s own tests. Structured after
/// <see cref="LongTextValueTypeHandlerTests"/> for the concerns the two share (Descriptor, a
/// length-cap boundary, Write/Project/IsEmpty) and after
/// <see cref="EntityReferenceValueTypeHandlerTests"/> for the object-valued wire shape, since this is
/// the second type in the module whose payload is a JSON object rather than a scalar.
///
/// <para>
/// WHAT THIS FILE ESTABLISHES, and nothing beyond it:
/// </para>
///
/// <list type="number">
///   <item>the one-key <c>{ "html": … }</c> envelope is the ONLY accepted wire shape — a bare
///         string, a number, a bool, an array and a non-string <c>html</c> are all refused, which is
///         the decision the input-sanitization middleware's path-shaped carve-out forces;</item>
///   <item>the 50,000-character cap holds exactly at its boundary, AND is measured on the RAW input
///         before the sanitizer runs, which is the denial-of-service mitigation rather than a
///         cosmetic ordering;</item>
///   <item>what is stored has been through the RICH-TEXT allowlist specifically — asserted on
///         <c>style</c> and <c>img</c>, the two things the email profile permits and this one does
///         not, so the assertions cannot be satisfied by the wrong profile;</item>
///   <item>ordinary formatted prose survives, which is what makes the choice to sanitize-and-store
///         rather than reject-on-change liveable;</item>
///   <item>storage is <c>ValueLongText</c> and every other column, the Wave 4 target pair included,
///         is explicitly nulled;</item>
///   <item>the two <c>customFields.values.richText*</c> message keys exist in both locale files with
///         matching placeholder sets.</item>
/// </list>
///
/// <para>
/// WHAT THIS FILE DOES NOT COVER, named rather than left for the next reader to discover:
/// </para>
///
/// <list type="bullet">
///   <item>the descriptor allowlists (<c>KnownFieldConfigTypes</c>,
///         <c>ExpectedHasPlaceholder</c>/<c>ExpectedHasOptions</c>) live in
///         <see cref="ValueTypeHandlerDescriptorTests"/> and are that file's rows to add; the
///         Descriptor tests here pin this type's own strings, not the catalog's completeness;</item>
///   <item>the middleware carve-out itself (<c>values.*.html</c> in
///         <c>InputSanitizationOptions.HtmlBearingRoutes</c>) is Host/API's, and its own tests own
///         it. This file pins only the handler-side half of that bargain — that a bare string is
///         refused;</item>
///   <item>how a <c>WasExtractable: false</c> parse SURFACES to a client (the save handler's
///         <c>customFields.values.unsupportedType</c>) is
///         <c>SaveEntityCustomFieldValuesCommandHandler</c>'s behaviour, not this handler's.</item>
/// </list>
/// </summary>
public sealed partial class RichTextValueTypeHandlerTests
{
    /// <summary>
    /// The Descriptor's two contract strings, pinned as constants rather than written inline at their
    /// assertion, so a rename has one place to fail and the frontend contract is readable without
    /// reading a test body.
    /// </summary>
    private const string ExpectedLabelKey = "customField.valueTypes.richText";

    /// <summary>
    /// "rich-text", NOT the <c>"richtext"</c> that already exists in SCRIPE-Frontend's
    /// <c>FieldConfig["type"]</c> union — and the difference is load-bearing, so this constant is not
    /// a typo to be tidied. Verified in <c>SCRIPE-Frontend/src/core/ui/forms/generic-form.tsx</c>:
    /// <c>"richtext"</c> is a real union member (line 166) and does render a
    /// <c>&lt;RichTextEditor&gt;</c> (line 1278), but it is drawn by GenericForm's OWN switch and that
    /// arm reads and writes a BARE STRING (<c>value={formData[field.name] ?? ""}</c>,
    /// <c>onChange={(value) =&gt; handleChange(field.name, value)}</c>) — the one shape
    /// <see cref="RichTextValueTypeHandler.Parse"/> refuses. It is also absent from that file's
    /// <c>EXTENSION_DRAWN_FIELD_TYPES</c> set (<c>entity-reference</c>, <c>currency</c>,
    /// <c>duration</c>), so pointing at it would hand the core form a control that emits a value the
    /// write path 422s. See the handler's own Descriptor doc comment for the full reasoning; this test
    /// pins the string the handler actually ships, which is the only string a test can honestly pin.
    /// </summary>
    private const string ExpectedFieldConfigType = "rich-text";

    /// <summary>
    /// The cap, duplicated from the handler's own private const on purpose: a test that read the
    /// production constant would pass for any value of it, zero included.
    /// </summary>
    private const int MaxRichTextLength = 50_000;

    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private RichTextValueTypeHandler CreateHandler() => new(_localizer);

    private static CustomField Definition(string key = "coaching_notes") =>
        new() { Key = key, ValueType = CustomFieldValueType.RichText };

    private static JsonElement Json(string raw) => JsonDocument.Parse(raw).RootElement.Clone();

    /// <summary>
    /// Markup of an EXACT total character count, so the cap tests can sit on its boundary. The
    /// padding is plain ASCII inside one allowed element, i.e. markup the allowlist keeps verbatim —
    /// which matters for the accept-at-the-boundary case, where a value the sanitizer had rewritten
    /// would make the assertion about something other than the cap.
    /// </summary>
    private static string MarkupOfLength(int totalLength)
    {
        const string open = "<p>";
        const string close = "</p>";

        return open + new string('a', totalLength - open.Length - close.Length) + close;
    }

    [Fact]
    public void Type_ShouldBeRichText() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.RichText);

    // ── Descriptor ────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Descriptor_ShouldPinTheLabelKeyAndTheFrontendControl()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be(ExpectedLabelKey);
        descriptor.FieldConfigType.Should().Be(ExpectedFieldConfigType);
        // Text-family tone, shared with Text/LongText/Email/Url/Phone.
        descriptor.BadgeVariant.Should().Be("secondary");
        descriptor.HasPlaceholder.Should().BeTrue();
    }

    [Fact]
    public void Descriptor_ShouldNotClaimToOwnAnOptionsList()
    {
        // Load-bearing, not cosmetic -- the same assertion EntityReferenceValueTypeHandlerTests pins
        // for its own type: HasOptions is what SelectOptionsOwnership reads to decide a type is
        // Select-shaped, so declaring true here would REQUIRE a definition-level Options string this
        // type has no use for and route the markup through Select's option-id resolution.
        CreateHandler().Descriptor.HasOptions.Should().BeFalse();
    }

    // ── Parse: the wire shape ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Parse_ShouldReadTheMarkup_FromTheOneKeyObject()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse(Json("""{"html":"<p>x</p>"}"""));

        wasExtractable.Should().BeTrue();
        scalar.Should().BeOfTypeAndWhich<RichTextInput>().Subject.Html.Should().Be("<p>x</p>");
    }

    [Fact]
    public void Parse_ShouldTreatANullReferenceAsEmpty()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse(null);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldTreatJsonNullAsEmpty()
    {
        // A client clearing the field sends null, not an absent member: this is the ordinary
        // "delete what was there" submission and must not read as a shape error.
        var (scalar, wasExtractable) = CreateHandler().Parse(Json("null"));

        wasExtractable.Should().BeTrue();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldPassThroughADirectlyConstructedInput_ForInProcessCallers()
    {
        var direct = new RichTextInput("<p>x</p>");

        var (scalar, wasExtractable) = CreateHandler().Parse(direct);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeSameAs(direct);
    }

    [Theory]
    [InlineData("\"<p>x</p>\"")]
    [InlineData("42")]
    [InlineData("true")]
    [InlineData("""["<p>x</p>"]""")]
    public void Parse_ShouldRefuse_EveryJsonShapeThatIsNotAnObject(string raw)
    {
        // THE BARE-STRING CASE IS THE ONE THAT MATTERS, and it is why this is a refusal rather than a
        // coercion. InputSanitizationMiddleware exempts a PATH -- values.*.html -- so a bare string at
        // values.myField arrives with every tag already stripped. Accepting it would report success
        // while storing prose whose paragraphs, links and lists had been deleted in transit; refusing
        // is what makes the carve-out load-bearing. The number/bool/array cases are the same
        // fail-closed posture Currency and EntityReference take for their own non-scalar payloads.
        var (scalar, wasExtractable) = CreateHandler().Parse(Json(raw));

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldRefuse_ABareClrString()
    {
        // Not the same code path as the JSON string in the theory above: an in-process caller hands
        // over a CLR object, and a bare string has to be refused there too, or the two entry points
        // disagree about what a valid rich-text value is.
        var (scalar, wasExtractable) = CreateHandler().Parse("<p>x</p>");

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldRefuse_WhenTheHtmlMemberIsNotAString()
    {
        // No JSON number can be markup. Coercing it with ToString() would push a guaranteed failure
        // downstream and report it with the wrong message.
        var (scalar, wasExtractable) = CreateHandler().Parse(Json("""{"html":42}"""));

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldTreatAnObjectWithNoHtmlMember_AsEmpty_NotAsUnextractable()
    {
        // WHAT THE HANDLER ACTUALLY DOES, and why that is the right answer: TryReadStringProperty
        // reads absent, JSON-null and null-valued identically -- as "no markup", with success -- which
        // is the reading every other optional property in this module gets. The alternative, treating
        // {} as a shape error, would refuse the one submission that is unambiguously honest: a client
        // sending the envelope with nothing in it. Read as empty it clears the field, and a REQUIRED
        // field still fails its own required check in the save handler rather than being saved blank.
        var (scalar, wasExtractable) = CreateHandler().Parse(Json("{}"));

        wasExtractable.Should().BeTrue();
        scalar.Should().BeOfTypeAndWhich<RichTextInput>().Subject.Html.Should().BeNull();
        // ... and reads as empty from there, which is the half that makes it a CLEAR rather than a
        // stored blank envelope.
        CreateHandler().IsEmpty(scalar).Should().BeTrue();
    }

    // ── IsEmpty ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNothingAndForBlankMarkup()
    {
        var handler = CreateHandler();

        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty(new RichTextInput(null)).Should().BeTrue();
        handler.IsEmpty(new RichTextInput("")).Should().BeTrue();
        // Whitespace counts as empty, matching LongText: an editor that leaves a stray newline behind
        // has not stored a value, and a field the user cleared should read as cleared.
        handler.IsEmpty(new RichTextInput("   ")).Should().BeTrue();
    }

    [Fact]
    public void IsEmpty_ShouldBeFalse_ForAnUnrecognisedShape()
    {
        // Defensively NOT empty, so Validate gets to refuse it explicitly with richTextInvalidShape
        // instead of this cheap check waving it through as "nothing to save" -- the same posture
        // EntityReferenceValueTypeHandler.IsEmpty takes.
        CreateHandler().IsEmpty("<p>x</p>").Should().BeFalse();
    }

    [Fact]
    public void MarkupThatSanitizesToNothing_IsNotEmpty_ButStoresNothingAndReadsBackAsNull()
    {
        // THE OUTCOME SOMEONE WILL HAVE TO REASON ABOUT, pinned end to end rather than left implied,
        // because "the user typed something and we stored nothing" is a support question waiting to
        // happen. IsEmpty says NOT empty, deliberately: deciding whether markup renders to nothing
        // means parsing it, which is Validate's bounded work and not a question a per-field cheap
        // check should be answering on every save. So the value is validated, the allowlist removes
        // all of it, an empty string is stored, and the read projects null. Nothing is refused
        // anywhere along that path, and that is the honest description of it -- the field ends up
        // cleared. The choice being pinned here is that this is a CLEAR and not a 422, which follows
        // from the handler's own reason for not rejecting on sanitizer change: the sanitizer answers
        // "was anything changed", never "was an attack attempted".
        var handler = CreateHandler();
        var scalar = new RichTextInput("<script>alert(1)</script>");

        handler.IsEmpty(scalar).Should().BeFalse();

        var validated = handler.Validate(scalar, Definition());
        validated.IsSuccess.Should().BeTrue();
        validated.Value.Should().BeOfTypeAndWhich<string>().Subject.Should().BeEmpty();

        string? longText = "sentinel";
        handler.Write(validated.Value, Writer(v => longText = v));
        longText.Should().BeEmpty();

        handler.Project(Reader(longText)).Should().BeNull();
    }

    // ── Validate: the shape refusal ───────────────────────────────────────────────────────────

    [Fact]
    public void Validate_ShouldRefuseAScalarItDidNotParse_WithTheInvalidShapeMessage()
    {
        // Only reachable if a caller invokes Validate without Parse -- a shape Parse never produces.
        // It fails closed with its own message rather than treating the value as blank, so a mis-wired
        // caller is told what is wrong instead of silently clearing a field.
        _localizer["customFields.values.richTextInvalidShape", Arg.Any<object>()]
            .Returns("Bad shape");

        var result = CreateHandler().Validate("<p>x</p>", Definition("coaching_notes"));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
        // The field key, not a generic message: a save carrying twenty fields has to say which one.
        _ = _localizer.Received(1)[
            "customFields.values.richTextInvalidShape",
            Arg.Is<object>(a =>
                (string)a.GetType().GetProperty("key")!.GetValue(a)! == "coaching_notes"
            )
        ];
    }

    // ── Validate: the cap, and the order it runs in ───────────────────────────────────────────

    [Fact]
    public void Validate_Accepts_MarkupOfExactlyTheCap()
    {
        // Exactly at the bound: must pass. Off-by-one here is the whole risk -- same reasoning as
        // LongTextValueTypeHandlerTests' own 10,000-character test.
        var result = CreateHandler()
            .Validate(new RichTextInput(MarkupOfLength(MaxRichTextLength)), Definition());

        result.IsSuccess.Should().BeTrue();
        // The validated form IS the storable string, not the envelope -- Write persists it directly.
        result.Value.Should().BeOfType<string>();
    }

    [Fact]
    public void Validate_Rejects_MarkupOneCharacterOverTheCap()
    {
        _localizer["customFields.values.richTextTooLong", Arg.Any<object>()].Returns("Too long");

        var result = CreateHandler()
            .Validate(new RichTextInput(MarkupOfLength(MaxRichTextLength + 1)), Definition());

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Validate_Rejection_CarriesTheFieldKey_TheCap_AndTheMaxLengthErrorCode()
    {
        _localizer["customFields.values.richTextTooLong", Arg.Any<object>()].Returns("Too long");

        var result = CreateHandler()
            .Validate(
                new RichTextInput(MarkupOfLength(MaxRichTextLength + 1)),
                Definition("coaching_notes")
            );

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.MaxLength);
        _ = _localizer.Received(1)[
            "customFields.values.richTextTooLong",
            Arg.Is<object>(a =>
                (string)a.GetType().GetProperty("key")!.GetValue(a)! == "coaching_notes"
                && (int)a.GetType().GetProperty("max")!.GetValue(a)! == MaxRichTextLength
            )
        ];
    }

    [Fact]
    public void Validate_ShouldMeasureTheRawInput_BEFORE_Sanitizing()
    {
        // THE DENIAL-OF-SERVICE MITIGATION, and the only test in this file that pins the ORDER of the
        // two steps rather than either step alone. SanitizeRichText runs a real HTML parser; handing
        // an unbounded body to a parser IS the attack, and the cap in front of it is the defence. So
        // the cap has to be measured on what arrived, not on what survived.
        //
        // The input is 2,000 <img> tags: over the cap raw, and guaranteed to sanitize to nothing,
        // because the rich-text profile permits no <img> and an <img> has no child nodes for
        // KeepChildNodes to rescue. The first two assertions establish that premise from the sanitizer
        // itself rather than asserting it in a comment -- without them "still refused" would prove
        // nothing, since a cap applied AFTER sanitizing would also refuse an input that stayed large.
        const string tag = """<img src="https://tracker.test/pixel.gif">""";
        var html = string.Concat(Enumerable.Repeat(tag, 2_000));

        html.Length.Should().BeGreaterThan(MaxRichTextLength);
        HtmlAllowlistSanitizer.SanitizeRichText(html).Length.Should().BeLessThan(MaxRichTextLength);

        _localizer["customFields.values.richTextTooLong", Arg.Any<object>()].Returns("Too long");

        var result = CreateHandler().Validate(new RichTextInput(html), Definition());

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.MaxLength);
    }

    // ── Validate: what the allowlist actually removes ─────────────────────────────────────────

    [Fact]
    public void Validate_ShouldRemoveScriptElementsAndTheirContents()
    {
        var stored = Stored("<p>Keep this</p><script>alert(1)</script>");

        stored.Should().Contain("Keep this");
        stored.Should().NotContain("script");
        // The SOURCE too, not just the tag: keeping a removed element's text would paste the script
        // body into the visible prose.
        stored.Should().NotContain("alert");
    }

    [Fact]
    public void Validate_ShouldRemoveEventHandlerAttributes()
    {
        var stored = Stored("""<p onclick="steal()">Keep this</p>""");

        stored.Should().Contain("Keep this");
        stored.Should().NotContain("onclick");
        stored.Should().NotContain("steal");
    }

    [Fact]
    public void Validate_ShouldRemoveAJavaScriptUrl_WhileKeepingTheLinkText()
    {
        var stored = Stored("""<p><a href="javascript:steal()">Keep this</a></p>""");

        stored.Should().Contain("Keep this");
        stored.Should().NotContain("javascript");
        stored.Should().NotContain("steal");
    }

    [Fact]
    public void Validate_ShouldRemoveStyleBlocks()
    {
        var stored = Stored("<style>p{color:red}</style><p>Keep this</p>");

        stored.Should().Contain("Keep this");
        stored.Should().NotContain("<style");
        stored.Should().NotContain("color:red");
    }

    [Fact]
    public void Validate_ShouldUseTheRichTextProfile_NotTheEmailOne()
    {
        // THE TEST THAT NAMES THE PROFILE. Every assertion in the four tests above is satisfied by
        // SanitizeEmail as well -- it refuses script, event handlers, javascript: and <style> too --
        // so none of them can tell the two profiles apart, and a mutation from SanitizeRichText to
        // SanitizeEmail would leave them all green. These two things are exactly where the profiles
        // differ: the email allowlist PERMITS the inline style attribute and <img>, because mail
        // layout is built from them, and the rich-text allowlist refuses both, because an inline style
        // lets untrusted content overlay real UI chrome and a remote image URL is a tracking beacon
        // that fires for every viewer.
        var stored = Stored(
            """<p style="position:fixed;top:0">Keep this</p><img src="https://tracker.test/p.gif">"""
        );

        stored.Should().Contain("Keep this");
        stored.Should().NotContain("style");
        stored.Should().NotContain("position");
        stored.Should().NotContain("img");
        stored.Should().NotContain("tracker.test");
    }

    [Fact]
    public void Validate_ShouldKeepAnOrdinaryFormattedDocumentIntact()
    {
        // The other half of the sanitize-and-store decision, and the reason it is liveable: the markup
        // a controlled editor actually produces comes through untouched. A sanitizer that trimmed
        // honest prose would make every save a small unexplained edit, which is the failure the
        // handler's own doc comment weighs reject-on-change against.
        const string html =
            """<p><strong>Hello</strong> <a href="https://example.test">docs</a></p>""";

        Stored(html).Should().Be(html);
    }

    [Fact]
    public void Validate_ShouldKeepHeadingsAndLists()
    {
        // Named separately from the paragraph case because these are the elements the feature exists
        // for -- a coaching note with a heading and a bulleted list -- and an allowlist that quietly
        // dropped <ul>/<li> would still pass the paragraph test above.
        var stored = Stored("<h2>Drills</h2><ul><li>Passing</li><li>Shooting</li></ul>");

        stored.Should().Contain("<h2>Drills</h2>");
        stored.Should().Contain("<li>Passing</li>");
        stored.Should().Contain("<li>Shooting</li>");
    }

    // ── Write / Project ───────────────────────────────────────────────────────────────────────

    [Fact]
    public void Write_ShouldSetTheLongTextColumnAndNullEveryOther()
    {
        string? text = "sentinel";
        decimal? number = 1m;
        bool? boolean = true;
        DateTime? date = DateTime.UtcNow;
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = "sentinel";
        string? longText = null;
        string? currencyCode = "sentinel";
        string? targetKey = "sentinel";
        Guid? targetId = Guid.NewGuid();

        CreateHandler()
            .Write(
                "<p>x</p>",
                new ValueColumnWriter(
                    v => text = v,
                    v => number = v,
                    v => boolean = v,
                    v => date = v,
                    v => dateOnly = v,
                    v => timeZoneId = v,
                    v => longText = v,
                    v => currencyCode = v,
                    v => targetKey = v,
                    v => targetId = v
                )
            );

        longText.Should().Be("<p>x</p>");
        text.Should().BeNull();
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().BeNull();
        timeZoneId.Should().BeNull();
        // The three columns LongTextValueTypeHandler.Write -- written before they existed -- leaves
        // untouched, and which this type nulls on purpose: a definition converted from a reference
        // type to RichText would otherwise keep a live target pair on the row, which is exactly what
        // D25's "exactly one column populated per row" invariant forbids.
        currencyCode.Should().BeNull();
        targetKey.Should().BeNull();
        targetId.Should().BeNull();
    }

    [Fact]
    public void Project_ShouldReturnTheStoredMarkupInTheSameEnvelopeTheWriteSideAccepts()
    {
        var projected = CreateHandler().Project(Reader("<p>x</p>"));

        projected
            .Should()
            .BeOfTypeAndWhich<RichTextProjection>()
            .Subject.Html.Should()
            .Be("<p>x</p>");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Project_ShouldReturnNull_ForABlankColumn_NotAnEnvelopeAroundNothing(string? stored)
    {
        // null is what "never filled in" looks like everywhere else in this module; wrapping nothing
        // would make an untouched field indistinguishable from one deliberately emptied.
        CreateHandler().Project(Reader(stored)).Should().BeNull();
    }

    [Fact]
    public void ValidateThenWriteThenProject_ShouldRoundTripTheSanitizedMarkup()
    {
        // The full trip, and the load-bearing half of the decision not to reject on sanitizer change:
        // the read hands back the STORED value verbatim, so the editor shows exactly what was kept the
        // next time it loads rather than the product claiming the input was accepted as typed.
        const string html = """<p>See <a href="https://example.test">docs</a></p>""";
        var handler = CreateHandler();

        var validated = handler.Validate(new RichTextInput(html), Definition());
        validated.IsSuccess.Should().BeTrue();

        string? longText = null;
        handler.Write(validated.Value, Writer(v => longText = v));

        handler
            .Project(Reader(longText))
            .Should()
            .BeOfTypeAndWhich<RichTextProjection>()
            .Subject.Html.Should()
            .Be(html);
    }

    // ── The locale contract ───────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("customFields.values.richTextInvalidShape")]
    [InlineData("customFields.values.richTextTooLong")]
    // Wave 3.4 follow-up (review finding P3): the three media-reference keys were added THIS wave,
    // alongside the two RichText keys this theory already covered, and were read by no test at all --
    // delete customFields.values.mediaReferenceOwnerMismatch from ar.json (the wave's most
    // security-relevant refusal) and the suite stayed green. Not a new home for this assertion; the
    // existing generic theory already took a dotted key, so three more rows is the whole fix.
    [InlineData("customFields.values.mediaReferenceNotFound")]
    [InlineData("customFields.values.mediaReferenceOwnerMismatch")]
    [InlineData("customFields.values.mediaReferenceNotAnImage")]
    public void BothLocaleFiles_ShouldCarryTheMessageKey_WithTheSamePlaceholders(string dottedKey)
    {
        // This module has no en/ar parity gate of its own -- nothing under tests/ reads
        // CustomFields.Application/Resources/*.json, so there was no existing home for this assertion
        // and it is not duplicated from one. (API.IntegrationTests/LocalizationTests.cs exercises the
        // localizer's file-resolution tiers, not key coverage.)
        //
        // The placeholder comparison is the part worth having: a key present in both files but missing
        // {max} in one produces a message that silently omits the limit it is telling the user about,
        // which no "the key exists" assertion can see. The files are read from the working tree rather
        // than the test output because they are not copied to output -- the module's csproj declares
        // no Content item for Resources.
        var en = ReadResourceValue("en.json", dottedKey);
        var ar = ReadResourceValue("ar.json", dottedKey);

        en.Should().NotBeNullOrWhiteSpace();
        ar.Should().NotBeNullOrWhiteSpace();
        // Not the same string: an Arabic message identical to the English one means the translation
        // was never written, only the key.
        ar.Should().NotBe(en);
        Placeholders(ar).Should().BeEquivalentTo(Placeholders(en));
    }

    [Fact]
    public void TheTooLongMessage_ShouldSpendTheLimitPlaceholder_InBothLocales()
    {
        // Named on its own because the parity test above only proves the two files AGREE: two files
        // that both omit {max} agree perfectly, and both ship a message telling the user they exceeded
        // a limit without saying what it was. The handler passes max, so both files must spend it.
        foreach (var file in new[] { "en.json", "ar.json" })
        {
            Placeholders(ReadResourceValue(file, "customFields.values.richTextTooLong"))
                .Should()
                .Contain("max", $"{file} must render the limit it is refusing against");
        }
    }

    private static IReadOnlyCollection<string> Placeholders(string? message) =>
        MyRegex()
            .Matches(message ?? string.Empty)
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    private static string? ReadResourceValue(string fileName, string dottedKey)
    {
        var path = Path.Combine(
            FindRepoRoot(),
            "src",
            "Modules",
            "CustomFields",
            "CustomFields.Application",
            "Resources",
            fileName
        );

        File.Exists(path).Should().BeTrue($"expected {path} to exist");

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var node = document.RootElement;

        foreach (var segment in dottedKey.Split('.'))
        {
            node.TryGetProperty(segment, out var child)
                .Should()
                .BeTrue($"{fileName} is missing '{segment}' on the path to '{dottedKey}'");
            node = child;
        }

        return node.GetString();
    }

    /// <summary>
    /// Mirrors <c>RepoSourceLocator.FindRepoRoot</c> (Entitlements.Application.Tests) and the private
    /// copy in <c>AllControllersPermissionEnforcementCatalogParityTests</c>: walk up from the test
    /// assembly's output directory to the solution file. A third copy rather than a shared helper for
    /// the reason those two are already separate copies — no test project references another.
    /// </summary>
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SCRIPE-Backend.slnx")))
        {
            dir = dir.Parent;
        }

        if (dir is null)
        {
            throw new InvalidOperationException(
                "Could not locate SCRIPE-Backend.slnx by walking up from the test assembly's base "
                    + $"directory ({AppContext.BaseDirectory})."
            );
        }

        return dir.FullName;
    }

    // ── Local harness ─────────────────────────────────────────────────────────────────────────

    /// <summary>What Validate keeps for a piece of markup, as the string Write would persist.</summary>
    private string Stored(string html)
    {
        var result = CreateHandler().Validate(new RichTextInput(html), Definition());

        result.IsSuccess.Should().BeTrue();
        return result.Value.Should().BeOfTypeAndWhich<string>().Subject;
    }

    /// <summary>
    /// A writer that captures ValueLongText and discards the rest. Used only by tests whose subject is
    /// the round trip; <see cref="Write_ShouldSetTheLongTextColumnAndNullEveryOther"/> builds the full
    /// ten-column writer itself, because there the other nine ARE the assertion.
    /// </summary>
    private static ValueColumnWriter Writer(Action<string?> captureLongText) =>
        new(
            _ => { },
            _ => { },
            _ => { },
            _ => { },
            _ => { },
            _ => { },
            captureLongText,
            _ => { },
            _ => { },
            _ => { }
        );

    private static ValueColumnReader Reader(string? longText) =>
        new(null, null, null, null, null, null, longText, null, null, null);

    [GeneratedRegex(@"\{([A-Za-z0-9_]+)\}")]
    private static partial Regex MyRegex();
}
