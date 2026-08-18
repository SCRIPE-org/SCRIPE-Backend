using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace CustomFields.Application.Tests.ValueTypes;

public sealed class TextValueTypeHandlerTests
{
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private TextValueTypeHandler CreateHandler() => new(_localizer, NullLogger<TextValueTypeHandler>.Instance);

    [Fact]
    public void Type_ShouldBeText() =>
        CreateHandler().Type.Should().Be(CustomFieldValueType.Text);

    [Fact]
    public void Descriptor_ShouldMatchFrontendCatalog()
    {
        var descriptor = CreateHandler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.text");
        descriptor.BadgeVariant.Should().Be("secondary");
        descriptor.HasPlaceholder.Should().BeTrue();
        descriptor.HasOptions.Should().BeFalse();
        descriptor.FieldConfigType.Should().Be("text");
    }

    [Fact]
    public void Validate_ShouldSucceed_ForAnyNonNullScalar()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Text };

        var result = CreateHandler().Validate("hello", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("hello");
    }

    // Exactly at the bound: must pass. Off-by-one here is the whole risk.
    [Fact]
    public void Validate_Accepts_AStringOfExactly4000Characters()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Text };
        var value = new string('a', 4000);

        var result = CreateHandler().Validate(value, definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(value);
    }

    // One over: must return a validation Error, not throw, not pass through.
    [Fact]
    public void Validate_Rejects_AStringOf4001Characters()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Text, Key = "bio" };
        _localizer["customFields.values.textTooLong", Arg.Any<object>()].Returns("Too long");
        var value = new string('a', 4001);

        var result = CreateHandler().Validate(value, definition);

        result.IsSuccess.Should().BeFalse();
    }

    // The rejection must be a clean validation error carrying the field key,
    // matching how NumberValueTypeHandler reports its own failures. Note: the
    // task brief's suggested name referenced "the InvalidFormat error code", but
    // ErrorCodes.MaxLength ("Field exceeds maximum length") is the more specific
    // existing code for this exact failure, so this test (and the handler) uses
    // that instead -- see the report's noted deviation.
    [Fact]
    public void Validate_Rejection_CarriesTheFieldKey_AndTheMaxLengthErrorCode()
    {
        var definition = new CustomField { ValueType = CustomFieldValueType.Text, Key = "bio" };
        _localizer["customFields.values.textTooLong", Arg.Any<object>()].Returns("Too long");
        var value = new string('a', 4001);

        var result = CreateHandler().Validate(value, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.MaxLength);
        _ = _localizer.Received(1)["customFields.values.textTooLong",
            Arg.Is<object>(a =>
                (string)a.GetType().GetProperty("key")!.GetValue(a)! == "bio" &&
                (int)a.GetType().GetProperty("max")!.GetValue(a)! == 4000)];
    }

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 3 -- the ValidatorKind dispatch harness, proven by
    //  SwiftBic (ISO 9362, pure regex, no checksum, no jurisdiction judgment).
    // ──────────────────────────────────────────────

    [Fact]
    public void SwiftBic_Accepts_AValid8CharacterCode()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "swift", ValidatorKind = ValidatorKind.SwiftBic,
        };

        var result = CreateHandler().Validate("DEUTDEFF", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("DEUTDEFF");
    }

    [Fact]
    public void SwiftBic_Accepts_AValid11CharacterCode()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "swift", ValidatorKind = ValidatorKind.SwiftBic,
        };

        var result = CreateHandler().Validate("DEUTDEFF500", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("DEUTDEFF500");
    }

    [Fact]
    public void SwiftBic_Rejects_AMalformedCode()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "swift", ValidatorKind = ValidatorKind.SwiftBic,
        };
        _localizer["customFields.values.swiftBicInvalid", Arg.Any<object>()].Returns("Not a valid SWIFT/BIC code");

        // Starts with a digit -- 8 characters (under both the 11-char per-kind cap
        // and the global 4000 cap), so this exercises the pattern match itself,
        // not either length guard.
        var result = CreateHandler().Validate("1EUTDEFF", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 4 -- Iban (ISO 13616 shape + mod-97 checksum).
    //  Three cases, because they fail differently: a real published valid
    //  example; a shape-valid example with a WRONG check digit (the case a
    //  pattern-only implementation would wrongly accept -- this is what
    //  actually proves the checksum runs); and a shape-invalid example.
    // ──────────────────────────────────────────────

    [Fact]
    public void Iban_Accepts_ARealPublishedValidExample()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "iban", ValidatorKind = ValidatorKind.Iban,
        };

        // The Deutsche Bundesbank's own canonical sample IBAN, quoted
        // verbatim across ISO 13616 documentation and Wikipedia's IBAN
        // article.
        var result = CreateHandler().Validate("DE89370400440532013000", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("DE89370400440532013000");
    }

    [Fact]
    public void Iban_Rejects_AShapeValidExampleWithAWrongCheckDigit()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "iban", ValidatorKind = ValidatorKind.Iban,
        };
        _localizer["customFields.values.ibanInvalid", Arg.Any<object>()].Returns("Not a valid IBAN");

        // Same length and shape as the valid example above -- check digits
        // 89 -> 88. IbanPattern alone would accept this; only the mod-97
        // checksum catches it.
        var result = CreateHandler().Validate("DE88370400440532013000", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Iban_Rejects_AShapeInvalidExample()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "iban", ValidatorKind = ValidatorKind.Iban,
        };
        _localizer["customFields.values.ibanInvalid", Arg.Any<object>()].Returns("Not a valid IBAN");

        // BBAN portion is only 7 characters, short of the 11-character
        // minimum -- rejected on shape before any checksum is attempted.
        var result = CreateHandler().Validate("DE891234567", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 4 -- Imei (15-digit shape + Luhn checksum). Same
    //  three-case shape as Iban above, and for the same reason.
    // ──────────────────────────────────────────────

    [Fact]
    public void Imei_Accepts_ARealPublishedValidExample()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "imei", ValidatorKind = ValidatorKind.Imei,
        };

        // Wikipedia's own worked example for the Luhn algorithm article.
        var result = CreateHandler().Validate("490154203237518", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("490154203237518");
    }

    [Fact]
    public void Imei_Rejects_AShapeValidExampleWithAWrongCheckDigit()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "imei", ValidatorKind = ValidatorKind.Imei,
        };
        _localizer["customFields.values.imeiInvalid", Arg.Any<object>()].Returns("Not a valid IMEI");

        // Same 15-digit shape as the valid example above -- check digit
        // 8 -> 9. ImeiPattern alone would accept this; only Luhn catches it.
        var result = CreateHandler().Validate("490154203237519", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Imei_Rejects_AShapeInvalidExample()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "imei", ValidatorKind = ValidatorKind.Imei,
        };
        _localizer["customFields.values.imeiInvalid", Arg.Any<object>()].Returns("Not a valid IMEI");

        // 14 digits -- one short of the fixed 15-digit length. Rejected on
        // shape before any checksum is attempted.
        var result = CreateHandler().Validate("49015420323751", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 5 -- VehiclePlate (R11: deliberately permissive,
    //  no checksum).
    // ──────────────────────────────────────────────

    [Fact]
    public void VehiclePlate_Accepts_APermissiveShape()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "plate", ValidatorKind = ValidatorKind.VehiclePlate,
        };

        var result = CreateHandler().Validate("ABC-1234", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("ABC-1234");
    }

    [Fact]
    public void VehiclePlate_Rejects_ADisallowedCharacter()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "plate", ValidatorKind = ValidatorKind.VehiclePlate,
        };
        _localizer["customFields.values.vehiclePlateInvalid", Arg.Any<object>()].Returns("Not a valid plate");

        // '#' is outside the permitted ASCII-alphanumeric + space + hyphen set.
        var result = CreateHandler().Validate("AB#1234", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 5 -- EgyptianNationalId (14 digits, structure
    //  only -- no published checksum exists, see ValidatorPresets'
    //  EgyptianNationalIdPattern doc comment).
    // ──────────────────────────────────────────────

    [Fact]
    public void EgyptianNationalId_Accepts_AStructurallyValidExample()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "nid", ValidatorKind = ValidatorKind.EgyptianNationalId,
        };

        // Constructed example: century 2 (1900s), DOB 1990-05-15, governorate
        // 01, serial 1234, trailing digit 5 (unverified -- structure only).
        var result = CreateHandler().Validate("29005150112345", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("29005150112345");
    }

    [Fact]
    public void EgyptianNationalId_Rejects_AStructurallyInvalidExample()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "nid", ValidatorKind = ValidatorKind.EgyptianNationalId,
        };
        _localizer["customFields.values.egyptianNationalIdInvalid", Arg.Any<object>()]
            .Returns("Not a valid Egyptian National ID");

        // Month '13' -- no such month.
        var result = CreateHandler().Validate("29013150112345", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 5 -- SaudiNationalId (10 digits, structure + a
    //  real Luhn-family checksum). Three cases, same reasoning as Iban/Imei
    //  above.
    // ──────────────────────────────────────────────

    [Fact]
    public void SaudiNationalId_Accepts_AConstructedValidExample()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "said", ValidatorKind = ValidatorKind.SaudiNationalId,
        };

        var result = CreateHandler().Validate("1234567897", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("1234567897");
    }

    [Fact]
    public void SaudiNationalId_Rejects_AShapeValidExampleWithAWrongCheckDigit()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "said", ValidatorKind = ValidatorKind.SaudiNationalId,
        };
        _localizer["customFields.values.saudiNationalIdInvalid", Arg.Any<object>()]
            .Returns("Not a valid Saudi National ID");

        // Same 10-digit shape as the valid example above -- check digit
        // 7 -> 0. SaudiNationalIdPattern alone would accept this; only the
        // checksum catches it.
        var result = CreateHandler().Validate("1234567890", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void SaudiNationalId_Rejects_AShapeInvalidExample()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "said", ValidatorKind = ValidatorKind.SaudiNationalId,
        };
        _localizer["customFields.values.saudiNationalIdInvalid", Arg.Any<object>()]
            .Returns("Not a valid Saudi National ID");

        // Leading digit '0' -- neither '1' (citizen) nor '2' (resident/Iqama).
        var result = CreateHandler().Validate("0234567897", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 5 -- EmiratiNationalId (784-YYYY-XXXXXXX-C,
    //  structure only -- no published checksum exists, see
    //  EmiratiNationalIdPattern's doc comment).
    // ──────────────────────────────────────────────

    [Fact]
    public void EmiratiNationalId_Accepts_TheCanonicalHyphenatedFormat()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "eid", ValidatorKind = ValidatorKind.EmiratiNationalId,
        };

        var result = CreateHandler().Validate("784-1990-1234567-8", definition);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("784-1990-1234567-8");
    }

    [Fact]
    public void EmiratiNationalId_Rejects_AWrongCountryCodePrefix()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "eid", ValidatorKind = ValidatorKind.EmiratiNationalId,
        };
        _localizer["customFields.values.emiratiNationalIdInvalid", Arg.Any<object>()]
            .Returns("Not a valid Emirates ID");

        // '783' instead of the fixed '784' country-code prefix.
        var result = CreateHandler().Validate("783-1990-1234567-8", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // TRAP 2 / fact sheet §4.5: JsonStringEnumConverter's AllowIntegerValues
    // defaults to true, so an out-of-range integer like `999` deserializes
    // cleanly onto a nullable ValidatorKind and reaches this method untouched.
    // A switch with no default, or a default that fell through to "no validator
    // applied," would fail OPEN, violating S-1 -- the default arm must reject.
    [Fact]
    public void Validate_RejectsAnUnknownValidatorKind_FailingClosed()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "field", ValidatorKind = (ValidatorKind)999,
        };
        _localizer["customFields.unsupportedValidatorKind", Arg.Any<object>()].Returns("Not supported");

        var result = CreateHandler().Validate("anything", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
        result.Error!.Type.Should().Be(ErrorType.Validation);
    }

    // Regression on the pre-existing guard: a value that is BOTH over the global
    // 4000-char cap AND has a validator attached must still be rejected by the
    // global cap (ErrorCodes.MaxLength, {max}=4000) -- proving the existing check
    // still runs FIRST and is not bypassed or replaced by the new dispatch.
    // SwiftBic's own per-kind cap is 11, so if the dispatch ran first (or the
    // global check were dropped) this would surface as a different error
    // (InvalidFormat from the length mismatch, or a different {max}) instead.
    [Fact]
    public void Validate_StillEnforcesTheGlobal4000Cap_First()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "swift", ValidatorKind = ValidatorKind.SwiftBic,
        };
        _localizer["customFields.values.textTooLong", Arg.Any<object>()].Returns("Too long");
        var value = new string('A', 4001);

        var result = CreateHandler().Validate(value, definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.MaxLength);
        _ = _localizer.Received(1)["customFields.values.textTooLong",
            Arg.Is<object>(a => (int)a.GetType().GetProperty("max")!.GetValue(a)! == 4000)];
    }

    // TRAP 9: SaveEntityCustomFieldValuesCommandHandler gates the call to
    // Validate behind `if (!handler.IsEmpty(scalar))`, and IsEmpty (see
    // IsEmpty_ShouldBeTrue_ForNullOrWhitespace below) returns true for
    // whitespace -- so in production this method is NEVER invoked with a blank
    // scalar. A Text field with a validator attached therefore silently accepts
    // "   " unless IsRequired is ALSO set on the definition; that is IsRequired's
    // job, not this method's, and this test does not "fix" that here. What it
    // documents instead is that Validate itself supplies no independent
    // emptiness guard: called directly on whitespace (which production code
    // never does), it runs the attached validator like any other input and
    // correctly reports a format failure, not some special "was empty" outcome
    // -- the real boundary is enforced entirely by the caller's IsEmpty gate,
    // one layer above this method.
    [Fact]
    public void Validate_IsNotCalledForWhitespace()
    {
        var definition = new CustomField
        {
            ValueType = CustomFieldValueType.Text, Key = "swift", ValidatorKind = ValidatorKind.SwiftBic,
        };
        _localizer["customFields.values.swiftBicInvalid", Arg.Any<object>()].Returns("Not a valid SWIFT/BIC code");

        var result = CreateHandler().Validate("   ", definition);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // TRAP 10: a pattern that fails to construct (bad syntax, or an incompatible
    // RegexOptions.NonBacktracking pairing) throws ArgumentException at
    // static-field init, surfacing as TypeInitializationException on first
    // resolution of TextValueTypeHandler -- an opaque HTTP 500 on EVERY
    // custom-field save, including fields with no validator at all. Every
    // pattern lives on the one ValidatorPresets static class (see its own doc
    // comment), so touching any single preset forces the CLR to run every field
    // initializer in that class together. This test exercises Validate once per
    // CURRENTLY DEFINED ValidatorKind member (all 13; today SwiftBic, Iban, Imei,
    // VehiclePlate, EgyptianNationalId, SaudiNationalId and EmiratiNationalId have
    // real patterns, the other 6 hit the rejecting default) so that a
    // construction failure a future task introduces surfaces here as a test
    // failure instead of a production 500.
    [Fact]
    public void Validate_TouchesEveryValidatorKind_WithoutThrowing()
    {
        var handler = CreateHandler();

        foreach (var kind in Enum.GetValues<ValidatorKind>())
        {
            var definition = new CustomField
            {
                ValueType = CustomFieldValueType.Text, Key = "k", ValidatorKind = kind,
            };

            var act = () => handler.Validate("ABCDEFGH", definition);

            act.Should().NotThrow();
        }
    }

    [Fact]
    public void Write_ShouldSetTextColumnOnly()
    {
        string? text = null; decimal? number = 1; bool? boolean = true; DateTime? date = DateTime.UtcNow;

        CreateHandler().Write("hello", v => text = v, v => number = v, v => boolean = v, v => date = v);

        text.Should().Be("hello");
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
    }

    [Fact]
    public void Project_ShouldReturnTextColumn()
    {
        CreateHandler().Project("hello", null, null, null).Should().Be("hello");
    }

    [Fact]
    public void IsEmpty_ShouldBeTrue_ForNullOrWhitespace()
    {
        var handler = CreateHandler();
        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty("   ").Should().BeTrue();
        handler.IsEmpty("x").Should().BeFalse();
    }
}
