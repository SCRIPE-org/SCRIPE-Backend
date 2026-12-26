using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Wave 2 Step 2.5 Task 2: pins the ONE shared ValidatorKindOwnership gate
/// (sibling to CustomFieldOptionsOwnershipDriftTests / SelectOptionsOwnership)
/// that both CreateCustomFieldCommandHandler and UpdateCustomFieldCommandHandler
/// call before persisting CustomField.ValidatorKind/ValidatorParam.
///
/// The load-bearing case is <see cref="Update_ReadsValueTypeFromTheEntity_NotTheRequest"/>:
/// UpdateCustomFieldCommand carries no ValueType property at all, precisely so
/// the handler cannot trust a client-supplied value type for this decision --
/// it must read the already-loaded entity.ValueType instead. A handler that
/// (incorrectly) assumed "this is the validator gate, so treat every Update as
/// a Text field" would fail this test, because the fixture below updates a
/// Number field.
/// </summary>
public sealed class CustomFieldValidatorOwnershipDriftTests
{
    /// <summary>
    /// An ICurrentUser holding exactly the definition permissions the handler now re-checks.
    ///
    /// <para>
    /// Added when definition CRUD gained the defence-in-depth permission check its sibling value
    /// handlers already had. A substituted ICurrentUser denies by default, so before that check existed
    /// these tests passed while holding nothing -- precisely the signal the P-7 harness exists to
    /// produce. Granting only the permissions under test keeps that signal alive for the next guard.
    /// </para>
    /// </summary>
    private static ICurrentUser PermittedUser(Guid? tenantId = null)
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        user.HasPermission("custom-fields.update").Returns(true);
        user.HasPermission("custom-fields.delete").Returns(true);
        return user;
    }

    private const string EntityTypeKey = "contacts.person";
    private const string FieldKey = "shirt_size";

    // The 7 fixed-format members -- must NEVER carry a ValidatorParam.
    public static readonly TheoryData<ValidatorKind> NonParameterizedKinds = new()
    {
        ValidatorKind.Iban,
        ValidatorKind.EgyptianNationalId,
        ValidatorKind.SaudiNationalId,
        ValidatorKind.EmiratiNationalId,
        ValidatorKind.Imei,
        ValidatorKind.SwiftBic,
        ValidatorKind.VehiclePlate,
    };

    // The 6 parameterized members -- MUST carry a non-blank ValidatorParam.
    public static readonly TheoryData<ValidatorKind> ParameterizedKinds = new()
    {
        ValidatorKind.PostalCode,
        ValidatorKind.NumericRange,
        ValidatorKind.LengthRange,
        ValidatorKind.OneOfList,
        ValidatorKind.WildcardContains,
        ValidatorKind.WildcardStartsWith,
    };

    private static IValueTypeHandlerRegistry BuildRegistry(ILocalizer l) =>
        new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(l, NullLogger<TextValueTypeHandler>.Instance),
                new NumberValueTypeHandler(l),
                new BooleanValueTypeHandler(l),
                new DateValueTypeHandler(l),
                new SelectValueTypeHandler(l),
            }
        );

    private static ILocalizer BuildLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l["customFields.optionsRequired"].Returns("Options are required for a Select field.");
        l["customFields.optionsNotAllowed"]
            .Returns("Options are not allowed for a non-Select field.");
        l["customFields.unsupportedValidatorKind", Arg.Any<object>()]
            .Returns("Unsupported validator kind.");
        l["customFields.validatorKindNotAllowed", Arg.Any<object>()]
            .Returns("Validator not allowed on this value type.");
        l["customFields.validatorParamRequired", Arg.Any<object>()]
            .Returns("Validator param required.");
        l["customFields.validatorParamNotAllowed", Arg.Any<object>()]
            .Returns("Validator param not allowed.");
        l["customFields.postalCodeCountryUnsupported", Arg.Any<object>()]
            .Returns("Unsupported PostalCode country.");
        l["customFields.postalCodeCountryUaeUnsupported"]
            .Returns("The UAE has no national postal-code system.");
        l["customFields.validatorRangeParamInvalid", Arg.Any<object>()]
            .Returns("Malformed range parameter.");
        l["customFields.validatorRangeParamHasNoBound", Arg.Any<object>()]
            .Returns("Range parameter sets no bound.");
        return l;
    }

    private static async Task<Result<string>> RunCreateAsync(
        CustomFieldValueType valueType,
        string? options,
        ValidatorKind? validatorKind,
        string? validatorParam,
        ILocalizer l,
        IValueTypeHandlerRegistry registry
    )
    {
        var entityTypes = Substitute.For<IEntityTypeRegistry>();
        entityTypes.IsRegistered(EntityTypeKey).Returns(true);
        // Unlimited (-1) so the quota check (which runs BEFORE the validator
        // check in Handle) never short-circuits before the check this test
        // exists to pin -- same convention CustomFieldOptionsOwnershipDriftTests uses.
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var handler = new CreateCustomFieldCommandHandler(
            Substitute.For<ICustomFieldRepository>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICustomFieldsUnitOfWork>(),
            entityTypes,
            l,
            featureChecker,
            Substitute.For<IFieldDefinitionRepository>(),
            Substitute.For<IFieldVersionRepository>(),
            Substitute.For<IFieldOptionRepository>(),
            // Real builder (not a substitute): the accept-path theory cases
            // below reach this call, and an unconfigured
            // Substitute<...>.Build(...) would return null and throw
            // NullReferenceException before the handler ever gets to return a
            // Result.
            new FieldDefinitionBundleBuilder(registry),
            registry,
            Substitute.For<IFieldGroupRepository>(),
            Substitute.For<IFieldRestrictionQuery>(),
            CustomFieldScopePolicyTestDouble.AllowManagement()
        );

        var command = new CreateCustomFieldCommand(
            EntityTypeKey,
            FieldKey,
            "Shirt Size",
            null,
            null,
            null,
            valueType,
            false,
            options,
            0,
            false,
            validatorKind,
            validatorParam
        );

        return await handler.Handle(command, CancellationToken.None);
    }

    private static async Task<Result> RunUpdateAsync(
        CustomFieldValueType valueType,
        string? options,
        ValidatorKind? validatorKind,
        string? validatorParam,
        ILocalizer l,
        IValueTypeHandlerRegistry registry
    )
    {
        var repository = Substitute.For<ICustomFieldRepository>();
        var existingId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = existingId,
            EntityTypeKey = EntityTypeKey,
            Key = FieldKey,
            LabelEn = "Shirt Size",
            ValueType = valueType,
        };
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("encrypted-id").Returns(existingId);
        repository.GetByIdAsync(existingId, Arg.Any<CancellationToken>()).Returns(existingEntity);

        var handler = new UpdateCustomFieldCommandHandler(
            repository,
            Substitute.For<IFieldDefinitionRepository>(),
            Substitute.For<IFieldVersionRepository>(),
            Substitute.For<IFieldOptionRepository>(),
            idEncryption,
            Substitute.For<ICustomFieldsUnitOfWork>(),
            PermittedUser(),
            l,
            registry,
            Substitute.For<IFieldGroupRepository>(),
            Substitute.For<IEntityTypeRegistry>(),
            Substitute.For<IFieldRestrictionQuery>(),
            Substitute.For<IFieldVisibilityRuleLoader>(),
            CustomFieldScopePolicyTestDouble.AllowManagement()
        );

        // Deliberately: UpdateCustomFieldCommand has NO ValueType parameter.
        // The handler must derive the value type it gates against from the
        // entity loaded via repository.GetByIdAsync above, not from anything
        // on this command.
        var command = new UpdateCustomFieldCommand(
            "encrypted-id",
            "Shirt Size",
            null,
            null,
            null,
            false,
            options,
            0,
            true,
            validatorKind,
            validatorParam
        );

        return await handler.Handle(command, CancellationToken.None);
    }

    [Fact]
    public async Task Rejects_AnUndefinedValidatorKindInteger()
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);
        // TRAP 2: JsonStringEnumConverter is registered with AllowIntegerValues
        // defaulting true, so an out-of-range integer like this deserializes
        // cleanly onto the nullable ValidatorKind and reaches the handler
        // untouched. There is no registry for ValidatorKind (unlike
        // CustomFieldValueType), so the gate must reject it with Enum.IsDefined,
        // not a TryGet-a-handler pattern.
        var undefinedKind = (ValidatorKind)999;

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            undefinedKind,
            null,
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            undefinedKind,
            null,
            l,
            registry
        );

        createResult.IsSuccess.Should().BeFalse();
        updateResult.IsSuccess.Should().BeFalse();
        createResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        updateResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Theory]
    [InlineData(CustomFieldValueType.Number, null)]
    [InlineData(CustomFieldValueType.Boolean, null)]
    [InlineData(CustomFieldValueType.Date, null)]
    [InlineData(CustomFieldValueType.Select, "Small\nMedium")]
    public async Task Rejects_AValidatorOnANonTextValueType(
        CustomFieldValueType valueType,
        string? options
    )
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        // D4: validators are Text-only. Iban is a real, defined, non-parameterized
        // kind -- this proves the value-type gate rejects it on its own, independent
        // of membership/param checks.
        var createResult = await RunCreateAsync(
            valueType,
            options,
            ValidatorKind.Iban,
            null,
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            valueType,
            options,
            ValidatorKind.Iban,
            null,
            l,
            registry
        );

        createResult.IsSuccess.Should().BeFalse();
        updateResult.IsSuccess.Should().BeFalse();
        createResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        updateResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    /// <summary>
    /// TRAP 3, the load-bearing case: UpdateCustomFieldCommand carries no
    /// ValueType at all. This fixture updates an existing Number field while
    /// requesting a Text-only validator -- if the handler ever hardcoded
    /// CustomFieldValueType.Text (or otherwise ignored the persisted entity)
    /// instead of reading entity.ValueType, this would wrongly succeed.
    /// </summary>
    [Fact]
    public async Task Update_ReadsValueTypeFromTheEntity_NotTheRequest()
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Number,
            null,
            ValidatorKind.Iban,
            null,
            l,
            registry
        );

        updateResult.IsSuccess.Should().BeFalse();
        updateResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Theory]
    [MemberData(nameof(NonParameterizedKinds))]
    public async Task Rejects_AParamOnANonParameterizedKind(ValidatorKind kind)
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            "unexpected-param",
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            "unexpected-param",
            l,
            registry
        );

        createResult.IsSuccess.Should().BeFalse();
        updateResult.IsSuccess.Should().BeFalse();
        createResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        updateResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Theory]
    [MemberData(nameof(ParameterizedKinds))]
    public async Task Rejects_AMissingParamOnAParameterizedKind(ValidatorKind kind)
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        // Whitespace-only, not just null -- TRAP 5: the gate must use
        // IsNullOrWhiteSpace, and this theory proves it does.
        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            "   ",
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            "   ",
            l,
            registry
        );

        createResult.IsSuccess.Should().BeFalse();
        updateResult.IsSuccess.Should().BeFalse();
        createResult.Error.Code.Should().Be(ErrorCodes.Required);
        updateResult.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Theory]
    [InlineData(CustomFieldValueType.Text, null)]
    [InlineData(CustomFieldValueType.Number, null)]
    [InlineData(CustomFieldValueType.Boolean, null)]
    [InlineData(CustomFieldValueType.Date, null)]
    [InlineData(CustomFieldValueType.Select, "Small\nMedium")]
    public async Task Accepts_ANullValidatorOnAnyValueType(
        CustomFieldValueType valueType,
        string? options
    )
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(valueType, options, null, null, l, registry);
        var updateResult = await RunUpdateAsync(valueType, options, null, null, l, registry);

        createResult.IsSuccess.Should().BeTrue();
        updateResult.IsSuccess.Should().BeTrue();
    }

    [Theory]
    // A legally-configured parameterized kind, with its param present, must
    // also succeed -- proves the theories above aren't vacuously true by
    // rejecting everything regardless of input.
    [InlineData(ValidatorKind.NumericRange, "1,10")]
    [InlineData(ValidatorKind.Iban, null)]
    public async Task Accepts_ACorrectlyConfiguredValidatorOnATextField(
        ValidatorKind kind,
        string? param
    )
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            param,
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            param,
            l,
            registry
        );

        createResult.IsSuccess.Should().BeTrue();
        updateResult.IsSuccess.Should().BeTrue();
    }

    // ──────────────────────────────────────────────
    //  Wave 2 Step 2.5 Task 7 / ruling R9 -- PostalCode's own SECOND
    //  definition-time gate (country membership), layered on top of the
    //  generic presence/absence checks the theories above already cover.
    //  Deliberately deferred by Task 2's own report ("R9's country whitelist
    //  is explicitly T7's concern") -- these are the tests that close it.
    // ──────────────────────────────────────────────

    // "XX" is well-formed (exactly two ASCII letters) but is not one of the
    // 7 countries ValidatorPresets actually has a pattern for. The rejection
    // message must NAME the supported list so an admin can self-correct --
    // asserted here by inspecting the localizer call's own arguments (the
    // same reflection-based technique TextValueTypeHandlerTests uses to pin
    // textTooLong's {key}/{max} interpolation), not just the mocked return
    // string, since a mock's Returns(...) would pass even if the real handler
    // never passed the list through at all.
    [Fact]
    public async Task Rejects_AnUnsupportedButWellFormedPostalCodeCountry_NamingTheSupportedList()
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            ValidatorKind.PostalCode,
            "XX",
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            ValidatorKind.PostalCode,
            "XX",
            l,
            registry
        );

        createResult.IsSuccess.Should().BeFalse();
        updateResult.IsSuccess.Should().BeFalse();
        createResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        updateResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);

        // Both Create and Update went through the gate, so the key was
        // called twice, each time carrying "XX" and the full supported list.
        _ = l.Received(2)[
            "customFields.postalCodeCountryUnsupported",
            Arg.Is<object>(a =>
                (string)a.GetType().GetProperty("supportedCountries")!.GetValue(a)!
                    == ValidatorPresets.SupportedPostalCodeCountriesDisplay
                && (string)a.GetType().GetProperty("country")!.GetValue(a)! == "XX"
            )
        ];
    }

    // AE gets its OWN dedicated rejection, distinct from the generic
    // unsupported-country one above -- corrected post-implementation after
    // the coordinator flagged that R9's original eight-country list wrongly
    // included AE (the UAE has no national postal-code system at all). "XX"
    // is a typo an admin can fix by picking a real code off the list; "AE" is
    // a reasonable request with no valid answer, so it earns an explanation
    // rather than being folded into "not on our list" -- an admin who reads
    // "AE isn't supported, pick one of these seven" would reasonably keep
    // guessing; one who reads "the UAE has no postal-code system, leave this
    // field unvalidated" stops and does the right thing. Asserted the same
    // reflection-based way as the "XX" test above, against the DIFFERENT
    // localizer key (no {supportedCountries}/{country} interpolation on this
    // one -- the message is a fixed explanation, not a templated list).
    [Fact]
    public async Task Rejects_TheUaeCountryCode_WithAnExplanatoryMessage()
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            ValidatorKind.PostalCode,
            "AE",
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            ValidatorKind.PostalCode,
            "AE",
            l,
            registry
        );

        createResult.IsSuccess.Should().BeFalse();
        updateResult.IsSuccess.Should().BeFalse();
        createResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        updateResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);

        // The DEDICATED key, never the generic postalCodeCountryUnsupported
        // one -- proves AE takes its own distinct branch through the gate,
        // not just a lucky match against the generic message's wording.
        _ = l.Received(2)["customFields.postalCodeCountryUaeUnsupported"];
        _ = l.DidNotReceive()["customFields.postalCodeCountryUnsupported", Arg.Any<object>()];
    }

    // Lowercase "ae" must take the identical branch as "AE" -- the AE check
    // is a case-insensitive equality, not a raw string comparison, so this
    // pins that explicitly rather than trusting it by construction.
    [Fact]
    public async Task Rejects_TheLowercaseUaeCountryCode_TheSameWay()
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            ValidatorKind.PostalCode,
            "ae",
            l,
            registry
        );

        createResult.IsSuccess.Should().BeFalse();
        createResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        _ = l.Received(1)["customFields.postalCodeCountryUaeUnsupported"];
    }

    // Malformed SHAPE (not two ASCII letters at all), the OTHER axis of the
    // same gate -- "USA" is three letters, not a country code shape.
    [Theory]
    [InlineData("USA")] // 3 letters, not the 2-letter shape
    [InlineData("1A")] // not letters at all
    [InlineData("E")] // 1 letter, one short of the 2-letter shape
    public async Task Rejects_AMalformedShapePostalCodeCountry(string country)
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            ValidatorKind.PostalCode,
            country,
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            ValidatorKind.PostalCode,
            country,
            l,
            registry
        );

        createResult.IsSuccess.Should().BeFalse();
        updateResult.IsSuccess.Should().BeFalse();
        createResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        updateResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // R9's own explicit requirement: an admin typing "eg" must work, and must
    // not be a different code path from "EG" -- proven at the definition-time
    // gate (TryGetPostalCodePattern's own unit tests in ValidatorPresetsTests,
    // and TextValueTypeHandlerTests' value-time equivalent, cover the other
    // two layers).
    [Fact]
    public async Task Accepts_ALowercaseSupportedPostalCodeCountry()
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            ValidatorKind.PostalCode,
            "eg",
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            ValidatorKind.PostalCode,
            "eg",
            l,
            registry
        );

        createResult.IsSuccess.Should().BeTrue();
        updateResult.IsSuccess.Should().BeTrue();
    }

    // --------------------------------------------------------------
    //  Step 2.5 fix round, finding I-2 -- the OTHER half of Task 2's disclosed
    //  carry-forward. T2's report deferred "per-kind param SHAPE validation
    //  (PostalCode country whitelist, NumericRange parseability)" to T6/T7.
    //  T7 closed the PostalCode half above; the range half was never closed
    //  and no later task's report mentioned it again.
    //
    //  Without these gates the definition-time check only proved the param was
    //  non-blank, which produced two distinct live defects reachable through
    //  the ordinary admin form:
    //
    //  (1) A malformed param (e.g. "abc,def") saved cleanly and then rejected
    //      100% of submitted values at value time with a generic message. The
    //      field became permanently unsaveable for every end user, and the
    //      admin who misconfigured it was never told anything was wrong at the
    //      moment they could still fix it. R7's fail-closed value-time
    //      behaviour was correct throughout -- the error simply surfaced to the
    //      wrong person at the wrong time.
    //
    //  (2) A degenerate param of "," parsed SUCCESSFULLY (both sides blank is
    //      a legal "unbounded on this side" per TryParseLengthRange), leaving
    //      LengthRange with neither bound set -- a guard that cannot fail,
    //      accepting every value while an admin believes a length constraint
    //      is enforced. That is the same "false confidence" failure mode the
    //      AE PostalCode correction (R9) already rejected once in this step.
    //
    //  Both gates call the SAME TryParse* functions the value-time runners
    //  use (ValidatorPresets.TryParseNumericRange / TryParseLengthRange, pure
    //  and never-throwing), so definition time and value time cannot disagree
    //  about what a well-formed param is.
    // --------------------------------------------------------------

    public static readonly TheoryData<ValidatorKind, string> MalformedRangeParams = new()
    {
        // Neither side parses.
        { ValidatorKind.NumericRange, "abc,def" },
        { ValidatorKind.LengthRange, "abc,def" },
        // One side parses, the other does not.
        { ValidatorKind.NumericRange, "1,def" },
        { ValidatorKind.LengthRange, "1,def" },
        // Not two comma-separated parts at all.
        { ValidatorKind.NumericRange, "5" },
        { ValidatorKind.LengthRange, "5" },
        { ValidatorKind.NumericRange, "1,2,3" },
        { ValidatorKind.LengthRange, "1,2,3" },
        // Inverted bounds -- a min greater than the max can never match.
        { ValidatorKind.NumericRange, "9,1" },
        { ValidatorKind.LengthRange, "10,2" },
        // A negative CHARACTER count is nonsensical (LengthRange only).
        { ValidatorKind.LengthRange, "-3,10" },
    };

    [Theory]
    [MemberData(nameof(MalformedRangeParams))]
    public async Task Rejects_AMalformedRangeParamAtDefinitionTime(ValidatorKind kind, string param)
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            param,
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            param,
            l,
            registry
        );

        createResult.IsSuccess.Should().BeFalse();
        updateResult.IsSuccess.Should().BeFalse();
        createResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        updateResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // The degenerate case: "," is well-FORMED (TryParse* returns true) but
    // sets no bound at all. Asserted separately from the malformed theory
    // above precisely because the parser accepts it -- a gate written only as
    // "TryParse must succeed" would let this straight through.
    [Theory]
    [InlineData(ValidatorKind.NumericRange, ",")]
    [InlineData(ValidatorKind.LengthRange, ",")]
    [InlineData(ValidatorKind.NumericRange, " , ")]
    [InlineData(ValidatorKind.LengthRange, " , ")]
    public async Task Rejects_ARangeParamThatSetsNeitherBound(ValidatorKind kind, string param)
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        // Proves the premise rather than assuming it: this param really does
        // parse, so the rejection below can only come from the no-bound gate.
        if (kind == ValidatorKind.LengthRange)
        {
            ValidatorPresets
                .TryParseLengthRange(param, out var lengthMin, out var lengthMax)
                .Should()
                .BeTrue();
            lengthMin.Should().BeNull();
            lengthMax.Should().BeNull();
        }
        else
        {
            ValidatorPresets
                .TryParseNumericRange(param, out var numericMin, out var numericMax)
                .Should()
                .BeTrue();
            numericMin.Should().BeNull();
            numericMax.Should().BeNull();
        }

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            param,
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            param,
            l,
            registry
        );

        createResult.IsSuccess.Should().BeFalse();
        updateResult.IsSuccess.Should().BeFalse();
        createResult.Error.Code.Should().Be(ErrorCodes.Required);
        updateResult.Error.Code.Should().Be(ErrorCodes.Required);
    }

    // The inverse of the two theories above -- proves the new gates are not
    // vacuously rejecting every range param. One-sided bounds are legitimate
    // and must keep working (that is the whole point of TryParse*'s
    // optionally-blank sides).
    [Theory]
    [InlineData(ValidatorKind.NumericRange, "1,10")]
    [InlineData(ValidatorKind.NumericRange, "1,")]
    [InlineData(ValidatorKind.NumericRange, ",10")]
    [InlineData(ValidatorKind.NumericRange, "-5,5")]
    [InlineData(ValidatorKind.NumericRange, "1.5,2.5")]
    [InlineData(ValidatorKind.NumericRange, "3,3")]
    [InlineData(ValidatorKind.LengthRange, "2,15")]
    [InlineData(ValidatorKind.LengthRange, "2,")]
    [InlineData(ValidatorKind.LengthRange, ",15")]
    [InlineData(ValidatorKind.LengthRange, "0,1")]
    [InlineData(ValidatorKind.LengthRange, "4,4")]
    public async Task Accepts_AWellFormedRangeParamWithAtLeastOneBound(
        ValidatorKind kind,
        string param
    )
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            param,
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            param,
            l,
            registry
        );

        createResult.IsSuccess.Should().BeTrue();
        updateResult.IsSuccess.Should().BeTrue();
    }

    // The new range gates must not leak onto the other four parameterized
    // kinds -- OneOfList/WildcardContains/WildcardStartsWith params are
    // free-form text that legitimately contains (or is entirely made of)
    // commas, and PostalCode keeps its own country gate.
    [Theory]
    [InlineData(ValidatorKind.OneOfList, "abc,def")]
    [InlineData(ValidatorKind.OneOfList, ",")]
    [InlineData(ValidatorKind.WildcardContains, "abc,def")]
    [InlineData(ValidatorKind.WildcardStartsWith, ",")]
    public async Task Accepts_ACommaShapedParamOnANonRangeKind(ValidatorKind kind, string param)
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            param,
            l,
            registry
        );
        var updateResult = await RunUpdateAsync(
            CustomFieldValueType.Text,
            null,
            kind,
            param,
            l,
            registry
        );

        createResult.IsSuccess.Should().BeTrue();
        updateResult.IsSuccess.Should().BeTrue();
    }
}
