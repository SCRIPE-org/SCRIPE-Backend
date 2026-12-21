using System;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 4 follow-up. The per-definition reference target pin
/// (<c>CustomField.ReferenceTargetEntityTypeKey</c>) — an admin declaring "this field holds an
/// Employee" instead of every value naming its own target type, and the read-side answer a picker needs
/// for a field that is still empty.
///
/// <para>
/// THE TEST THIS FILE IS REALLY FOR is
/// <see cref="Validate_ShouldStoreTheValuesOwnTargetKey_NotTheDefinitionsPin"/> together with
/// <see cref="Project_ShouldStillReportTheOldTargetType_AfterTheDefinitionIsRePointed"/>. The pin is a
/// write-time constraint, and the tempting simplification — "the definition says Employee, so store
/// Employee" — is silently wrong: it makes the meaning of every already-stored row change the day an
/// admin re-points the field, destroying the one property that keeps a historical reference readable.
/// Those two tests fail on that simplification and on nothing else, which is why they are here rather
/// than folded into a general happy-path assertion.
/// </para>
///
/// <para>
/// The pin's DEFINITION-time half is covered here at the handler level and end-to-end through both
/// command handlers in <c>CustomFieldReferenceTargetOwnershipDriftTests</c> — for the same reason the
/// reference authorization gate has both a handler test and a command-handler test: a gate nothing
/// calls is decoration.
/// </para>
///
/// <para>
/// WAVE 3.4 GAVE THIS FILE A SECOND REASON TO EXIST. <see cref="FileValueTypeHandler"/> and
/// <see cref="ImageValueTypeHandler"/> do not opt into <see cref="IEntityTargetedValueTypeHandler"/> —
/// they INHERIT it from <see cref="EntityReferenceValueTypeHandler"/>, so both are pinnable whether or
/// not anyone intended them to be, and <c>hrms.staff-member</c> is a perfectly legal pin for the parent
/// type. The media section at the bottom pins both halves of what stops that from mattering: the
/// DEFINITION gate refuses every key but <c>media.file</c>, and the VALUE gate refuses a non-media
/// target even when a pin written out of band agrees with it. Without the second half, a pin that
/// predates these types (seeded, migrated or hand-edited) would be the whole check, and a File field
/// pinned at a staff member would start accepting staff-member ids.
/// </para>
///
/// <para>
/// WHAT THAT SECTION DOES NOT COVER, so nobody reads more into it than it proves: the owner-pair fence.
/// Requiring the referenced file to be owned by the record being edited is what ties a media value to
/// the caller's tenant, and it is asynchronous — it lives in <c>ValidateReferenceAsync</c> behind
/// <see cref="IMediaFileOwnershipReader"/>, which nothing in this file calls. It belongs to those two
/// handlers' own test files.
/// </para>
///
/// <para>
/// <see cref="IEntityTypeRegistry"/> is the REAL <see cref="EntityTypeRegistry"/>, following
/// <see cref="EntityReferenceValueTypeHandlerTests"/>: it is an in-memory dictionary with no I/O, and
/// using the real one is what genuinely exercises the canonical-casing behaviour half these tests are
/// about, rather than stubbing it into always agreeing.
/// </para>
/// </summary>
public sealed class ReferenceTargetPinTests
{
    private const string StaffKey = "hrms.staff-member";
    private const string UserKey = "identity.customer-account";
    private const string ThemeKey = "identity.theme";
    private const string FacilityKey = "facility.facility";
    private const string MediaFileKey = "media.file";

    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IEntityTypeRegistry _entityTypes = new EntityTypeRegistry();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IEntityReadAuthorizer _readAuthorizer =
        Substitute.For<IEntityReadAuthorizer>();

    /// <summary>
    /// Never configured, and never reached by anything in this file: the pin is a definition-time and
    /// read-time concern, and the media handlers' owner-pair fence lives behind the asynchronous
    /// <c>ValidateReferenceAsync</c>, which nothing here calls. A bare substitute is therefore the
    /// honest stand-in rather than a shortcut — if a test below ever started depending on it, that
    /// would mean the pin had grown a database read, which is itself worth noticing.
    /// </summary>
    private readonly IMediaFileOwnershipReader _mediaFiles =
        Substitute.For<IMediaFileOwnershipReader>();

    public ReferenceTargetPinTests()
    {
        _entityTypes.Register(StaffKey, "Hrms", "Staff Member", "الموظف", "staff-members");
        _entityTypes.Register(
            UserKey,
            "Identity",
            "Customer Account",
            "حساب العميل",
            "customer-accounts"
        );
        _entityTypes.Register(ThemeKey, "Identity", "Theme", "السمة", "themes");
        _entityTypes.Register(
            FacilityKey,
            "FacilityOperations",
            "Facility",
            "المنشأة",
            "facilities"
        );
        // Registered with the same permission resource and hasFrontendScreen: false MediaEntityTypeCatalog
        // uses in production, so the media tests below resolve this key exactly as the real registry
        // does rather than through a convenience registration of their own.
        _entityTypes.Register(
            MediaFileKey,
            "Media",
            "Media File",
            "ملف الوسائط",
            "medias",
            hasFrontendScreen: false
        );

        _readAuthorizer
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        // Same transparent, reversible stand-in EntityReferenceValueTypeHandlerTests uses: "enc:" makes
        // an accidentally-unencrypted id visible in an assertion instead of the two forms being
        // indistinguishable Guids.
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(c => "enc:" + c.Arg<Guid>());
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(c =>
            {
                var raw = c.Arg<string>();
                return
                    raw is not null
                    && raw.StartsWith("enc:", StringComparison.Ordinal)
                    && Guid.TryParse(raw[4..], out var id)
                    ? id
                    : (Guid?)null;
            });
    }

    private EntityReferenceValueTypeHandler EntityReference() =>
        new(_l, _entityTypes, _idEncryption, _readAuthorizer);

    private UserReferenceValueTypeHandler UserReference() =>
        new(_l, _entityTypes, _idEncryption, _readAuthorizer);

    private FileValueTypeHandler FileReference() =>
        new(_l, _entityTypes, _idEncryption, _readAuthorizer, _mediaFiles);

    private ImageValueTypeHandler ImageReference() =>
        new(_l, _entityTypes, _idEncryption, _readAuthorizer, _mediaFiles);

    private static CustomField Definition(
        string? pin = null,
        CustomFieldValueType valueType = CustomFieldValueType.EntityReference
    ) =>
        new()
        {
            Key = "line_manager",
            ValueType = valueType,
            ReferenceTargetEntityTypeKey = pin,
        };

    // ── Definition time: NormalizeTargetEntityTypeKey ────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Normalize_ShouldAcceptAnAbsentPin_AsUnpinned(string? submitted)
    {
        // Not a refusal, and this is the single most load-bearing assertion of the definition-time
        // half. Every reference field that exists today predates this column, so "unpinned" has to
        // remain a legal, reachable state -- if it were rejected, an admin could not save an edit to
        // any of them, and a Validate built on a required pin would refuse every value they hold.
        //
        // Blank and whitespace collapse to the same answer as null on purpose: Oracle coerces an
        // empty-string write to NULL, so a gate that treated "" as a real pin would behave differently
        // on Oracle than on the other two providers after one round trip.
        var result = EntityReference().NormalizeTargetEntityTypeKey(submitted);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
    }

    [Fact]
    public void Normalize_ShouldStoreTheRegistrysCanonicalKey_NotTheSubmittedCasing()
    {
        // The pin is later compared against a key the registry resolved, so it has to be stored in the
        // registry's own casing. Storing the admin's string would leave that comparison dependent on
        // whatever casing their client happened to send the day the field was configured.
        var result = EntityReference().NormalizeTargetEntityTypeKey("  HRMS.Staff-Member  ");

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(StaffKey);
    }

    [Fact]
    public void Normalize_ShouldRejectAnUnregisteredEntityType()
    {
        var result = EntityReference().NormalizeTargetEntityTypeKey("nope.not-a-type");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.UnknownEntityType);
    }

    [Fact]
    public void Normalize_ShouldRejectATargetTheTypesOwnAllowlistRefuses()
    {
        // The allowlist is a SECURITY decision owned by code, and this is the assertion that keeps it
        // one: pinning is configuration, so without this check an admin could type identity.theme into
        // a UserReference field's target and reach a shared marketplace catalog row with no tenant
        // scoping at all -- exactly the hazard UserReferenceValueTypeHandler's doc comment names. The
        // pin may only ever NARROW what the allowlist already permits.
        var result = UserReference().NormalizeTargetEntityTypeKey(ThemeKey);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Normalize_ShouldAcceptTheOneTargetUserReferenceAllows() =>
        UserReference().NormalizeTargetEntityTypeKey(UserKey).Value.Should().Be(UserKey);

    // ── Read time: ResolveTargetEntityTypeKey ────────────────────────────────────────────────

    [Fact]
    public void Resolve_ShouldReturnNull_ForAnUnpinnedEntityReference()
    {
        // The honest answer, not a defect. Any registered type is a legal EntityReference target, so an
        // unpinned EntityReference field genuinely cannot tell a picker what to show, and reporting a
        // guess would be worse than reporting nothing.
        EntityReference().ResolveTargetEntityTypeKey(null).Should().BeNull();
    }

    [Fact]
    public void Resolve_ShouldReturnIdentityUser_ForAnUnpinnedUserReference()
    {
        // UserReference's own doc comment has always claimed its target set is statically known, so "a
        // picker can be built against it today with no definition-level configuration at all". Until
        // this existed nothing surfaced that fact to a client, so no picker could act on it.
        UserReference().ResolveTargetEntityTypeKey(null).Should().Be(UserKey);
    }

    [Fact]
    public void Resolve_ShouldCanonicalizeAPinStoredBeforeNormalizationExisted() =>
        EntityReference().ResolveTargetEntityTypeKey("HRMS.STAFF-MEMBER").Should().Be(StaffKey);

    [Fact]
    public void Resolve_ShouldEchoAPinWhoseEntityTypeIsNoLongerRegistered()
    {
        // An entity type can be retired after a field was pinned to it (the registry is populated at
        // startup by whichever modules are deployed). Reporting what IS configured beats reporting
        // nothing: the lookup endpoint then refuses it with its own clear "unknown entity type",
        // whereas a null here would make the client silently render a plain text box as though the
        // field had never been pinned.
        EntityReference()
            .ResolveTargetEntityTypeKey("retired.type")
            .Should()
            .Be("retired.type");
    }

    // ── Value time: Validate against the pin ─────────────────────────────────────────────────

    [Fact]
    public void Validate_ShouldAcceptAValueWhoseTargetTypeMatchesThePin()
    {
        var id = Guid.NewGuid();

        var result = EntityReference()
            .Validate(new EntityReferenceInput(StaffKey, "enc:" + id), Definition(pin: StaffKey));

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Should()
            .BeOfTypeAndWhich<EntityReferenceValue>()
            .Which.Should()
            .BeEquivalentTo(new EntityReferenceValue(StaffKey, id));
    }

    [Fact]
    public void Validate_ShouldRejectAValueWhoseTargetTypeDisagreesWithThePin()
    {
        // facility.facility is registered AND a perfectly legal EntityReference target in general --
        // the unpinned test below proves that. It is refused here purely because the DEFINITION says
        // this field holds staff members, which is the whole point of the pin: a tenant-owned policy
        // layered on top of the code-owned allowlist.
        var result = EntityReference()
            .Validate(
                new EntityReferenceInput(FacilityKey, "enc:" + Guid.NewGuid()),
                Definition(pin: StaffKey)
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Validate_ShouldAcceptAnyAllowedTarget_WhenTheDefinitionIsUnpinned()
    {
        // The regression this guards: reading a null pin as "no target configured, therefore nothing is
        // valid" would refuse every write to every reference field created before the column existed.
        var result = EntityReference()
            .Validate(
                new EntityReferenceInput(FacilityKey, "enc:" + Guid.NewGuid()),
                Definition(pin: null)
            );

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Validate_ShouldMatchThePinCaseInsensitively()
    {
        // Matches IEntityTypeRegistry's own ConcurrentDictionary comparer. Both sides are normally
        // canonical already; the leniency exists for a pin written before Normalize did, where the
        // admin genuinely did choose this type and a casing difference is not their error.
        var result = EntityReference()
            .Validate(
                new EntityReferenceInput(StaffKey, "enc:" + Guid.NewGuid()),
                Definition(pin: "HRMS.Staff-Member")
            );

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Validate_ShouldCheckThePinBeforeDecryptingTheId()
    {
        // Ordering, not an accident: the more specific refusal wins. A submission with both a wrong
        // target type and a junk id must report the target type, because that is the mistake whoever
        // has to fix this made -- reporting "invalid id" would send them looking at the wrong thing.
        var result = EntityReference()
            .Validate(
                new EntityReferenceInput(FacilityKey, "not-even-encrypted"),
                Definition(pin: StaffKey)
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        result.Error.Code.Should().NotBe(ErrorCodes.InvalidId);
    }

    [Fact]
    public void Validate_ShouldCheckTheCodeOwnedAllowlistBeforeThePin()
    {
        // A UserReference field pinned (somehow) to a facility must be refused by the ALLOWLIST, not by
        // the pin agreeing with the submission. Otherwise a stale or hand-written pin would become a
        // way to widen the allowlist from data, which is precisely what keeping the allowlist in code
        // exists to prevent.
        var result = UserReference()
            .Validate(
                new EntityReferenceInput(FacilityKey, "enc:" + Guid.NewGuid()),
                Definition(pin: FacilityKey, valueType: CustomFieldValueType.UserReference)
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    // ── The invariant the pin must not break ─────────────────────────────────────────────────

    [Fact]
    public void Validate_ShouldStoreTheValuesOwnTargetKey_NotTheDefinitionsPin()
    {
        // Equal at this instant, because Validate refused every disagreement above -- so an
        // implementation that wrote the PIN instead of the submitted key would pass every other test in
        // this file. It is still wrong, and the next test shows why. Asserted through the real Write
        // path rather than on Validate's return value, because Write is what actually reaches a column.
        var id = Guid.NewGuid();
        var row = new CustomFieldValue();

        var validated = EntityReference()
            .Validate(
                new EntityReferenceInput("HRMS.Staff-Member", "enc:" + id),
                Definition(pin: StaffKey)
            );
        EntityReference().Write(validated.Value, row.ToWriter());

        row.ValueTargetEntityTypeKey.Should().Be(StaffKey);
        row.ValueTargetEntityId.Should().Be(id);
    }

    [Fact]
    public void Project_ShouldStillReportTheOldTargetType_AfterTheDefinitionIsRePointed()
    {
        // The reason the pin is a write-time constraint and never a read-time rewrite. An admin
        // re-points the field to facilities; every row already stored still points at a staff member,
        // and still says so. An implementation that resolved a value's target type FROM the definition
        // would have every one of these rows silently claim to be a facility reference -- unresolvable,
        // and indistinguishable from a genuine facility reference. This is the same invariant
        // EntityFieldValue.FieldVersionId exists for.
        var id = Guid.NewGuid();
        var storedRow = new CustomFieldValue
        {
            ValueTargetEntityTypeKey = StaffKey,
            ValueTargetEntityId = id,
        };

        // The definition has moved on; the row has not.
        var rePointed = Definition(pin: FacilityKey);
        rePointed.ReferenceTargetEntityTypeKey.Should().Be(FacilityKey);

        var projection = EntityReference().Project(storedRow.ToReader());

        projection
            .Should()
            .BeOfTypeAndWhich<EntityReferenceProjection>()
            .Which.EntityTypeKey.Should()
            .Be(StaffKey);
    }

    // ── Wave 3.4: the media reference types, whose pin is INHERITED rather than chosen ───────

    [Theory]
    [InlineData(StaffKey)]
    [InlineData(UserKey)]
    [InlineData(FacilityKey)]
    [InlineData(ThemeKey)]
    public void Normalize_ShouldRejectEveryPinButMediaFile_ForAFileField(string pin)
    {
        // Every key here is registered, and every one of them is a legal pin for the PARENT type --
        // Normalize_ShouldStoreTheRegistrysCanonicalKey_NotTheSubmittedCasing proves that for
        // hrms.staff-member. They are refused here purely because File's own code-owned allowlist has
        // one member. The pin may only ever NARROW that allowlist, never widen it, which is the same
        // property Normalize_ShouldRejectATargetTheTypesOwnAllowlistRefuses asserts for UserReference
        // and which matters more here: File and Image never asked to be pinnable at all.
        var result = FileReference().NormalizeTargetEntityTypeKey(pin);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Theory]
    [InlineData(StaffKey)]
    [InlineData(UserKey)]
    [InlineData(FacilityKey)]
    [InlineData(ThemeKey)]
    public void Normalize_ShouldRejectEveryPinButMediaFile_ForAnImageField(string pin)
    {
        // Asserted separately rather than through one parameterised pair, because Image declares its
        // OWN AllowedTargetKeys rather than reading File's -- deliberately, so either type can later be
        // narrowed or widened without the other following. Two independent allowlists need two
        // independent checks; sharing one test here would let a change to one of them pass unnoticed.
        var result = ImageReference().NormalizeTargetEntityTypeKey(pin);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Normalize_ShouldAcceptMediaFile_AndStoreTheRegistrysCanonicalCasing()
    {
        // The positive control for the two theories above: they must be refusing those four keys
        // specifically, not refusing everything -- an allowlist that admits nothing would satisfy them
        // both and make a File field impossible to configure at all.
        var file = FileReference().NormalizeTargetEntityTypeKey("  MEDIA.File  ");
        var image = ImageReference().NormalizeTargetEntityTypeKey("  MEDIA.File  ");

        file.IsSuccess.Should().BeTrue();
        file.Value.Should().Be(MediaFileKey);
        image.IsSuccess.Should().BeTrue();
        image.Value.Should().Be(MediaFileKey);
    }

    [Fact]
    public void Resolve_ShouldReturnMediaFile_ForAnUnpinnedMediaField()
    {
        // The counterpart of Resolve_ShouldReturnIdentityUser_ForAnUnpinnedUserReference: a
        // one-member allowlist answers a picker's question with no definition-level configuration at
        // all. Without ImplicitTargetEntityTypeKey both of these fall through to the base class's
        // honest null, and a client would have to be told the target per value for a type that has
        // exactly one.
        FileReference().ResolveTargetEntityTypeKey(null).Should().Be(MediaFileKey);
        ImageReference().ResolveTargetEntityTypeKey(null).Should().Be(MediaFileKey);
    }

    [Fact]
    public void Validate_ShouldRefuseANonMediaTarget_EvenWhenTheDefinitionsPinAgreesWithIt()
    {
        // THE HALF THAT SURVIVES A PIN NOBODY VALIDATED. Normalize refuses hrms.staff-member at
        // configuration time, but a definition seeded, migrated or hand-edited before these types
        // existed can still hold one -- and a Validate that checked only the pin would then AGREE with
        // a submitted staff-member value and store it, which is a File field quietly accepting employee
        // ids. The code-owned allowlist runs BEFORE the pin, so the value is refused anyway. Same
        // ordering Validate_ShouldCheckTheCodeOwnedAllowlistBeforeThePin asserts for UserReference,
        // restated for the two types whose allowlist is what makes media.file a legal target at all.
        var file = FileReference()
            .Validate(
                new EntityReferenceInput(StaffKey, "enc:" + Guid.NewGuid()),
                Definition(pin: StaffKey, valueType: CustomFieldValueType.File)
            );
        var image = ImageReference()
            .Validate(
                new EntityReferenceInput(StaffKey, "enc:" + Guid.NewGuid()),
                Definition(pin: StaffKey, valueType: CustomFieldValueType.Image)
            );

        file.IsFailure.Should().BeTrue();
        file.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        image.IsFailure.Should().BeTrue();
        image.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Validate_ShouldAcceptAMediaFileTarget_ForBothMediaTypes()
    {
        // Positive control for the refusal above, and the assertion that keeps it from being satisfied
        // by a handler that refuses every target. Only the SYNCHRONOUS half runs here: whether this
        // caller may attach this particular file to this particular record is the owner-pair fence's
        // question, it needs a database read, and it is not this file's -- see the class doc comment.
        var id = Guid.NewGuid();

        var file = FileReference()
            .Validate(
                new EntityReferenceInput(MediaFileKey, "enc:" + id),
                Definition(pin: MediaFileKey, valueType: CustomFieldValueType.File)
            );
        var image = ImageReference()
            .Validate(
                new EntityReferenceInput(MediaFileKey, "enc:" + id),
                Definition(pin: MediaFileKey, valueType: CustomFieldValueType.Image)
            );

        file.IsSuccess.Should().BeTrue();
        file.Value.Should()
            .BeOfTypeAndWhich<EntityReferenceValue>()
            .Which.Should()
            .BeEquivalentTo(new EntityReferenceValue(MediaFileKey, id));
        image.IsSuccess.Should().BeTrue();
        image
            .Value.Should()
            .BeOfTypeAndWhich<EntityReferenceValue>()
            .Which.Should()
            .BeEquivalentTo(new EntityReferenceValue(MediaFileKey, id));
    }

    // ── The shared ownership helper ──────────────────────────────────────────────────────────

    [Fact]
    public void Ownership_ShouldRefuseATargetKeyOnAValueTypeThatTargetsNothing()
    {
        // A Text field with a target entity type is meaningless configuration, and accepting it would
        // be worse than meaningless: nothing on the value path would ever read or enforce it, so an
        // admin would believe a constraint existed where none did.
        var registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[] { new NumberValueTypeHandler(_l), EntityReference() }
        );

        var result = registry.NormalizeTargetEntityType(CustomFieldValueType.Number, StaffKey, _l);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Ownership_ShouldAcceptAnAbsentTargetKeyOnAValueTypeThatTargetsNothing()
    {
        // Otherwise every Text/Number/Boolean field ever created would fail its next save.
        var registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[] { new NumberValueTypeHandler(_l) }
        );

        var result = registry.NormalizeTargetEntityType(CustomFieldValueType.Number, null, _l);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
    }

    [Fact]
    public void Ownership_ShouldDegradeRatherThanThrow_ForAValueTypeWithNoRegisteredHandler()
    {
        // Same posture every other TryGet call site in this module takes: a stored ValueType whose
        // handler registration has gone missing must not turn one corrupt row into a 500. It reports no
        // target on the read side -- and still REFUSES a submitted one, because accepting configuration
        // nothing can enforce is the worse of the two failures.
        var empty = new ValueTypeHandlerRegistry(Array.Empty<IValueTypeHandler>());

        empty.OwnsTargetEntityType(CustomFieldValueType.EntityReference).Should().BeFalse();
        empty
            .ResolveTargetEntityType(CustomFieldValueType.EntityReference, StaffKey)
            .Should()
            .BeNull();
        empty
            .NormalizeTargetEntityType(CustomFieldValueType.EntityReference, StaffKey, _l)
            .IsFailure.Should()
            .BeTrue();
    }

    [Fact]
    public void Ownership_ShouldRecogniseTheCapability_NotTheConcreteClass()
    {
        // The correction ruling R9.5 made for options, applied here up front rather than after the same
        // bug: a hardcoded "EntityReference or UserReference" test would silently refuse every target
        // key on a third targeted type the day one ships, before its own handler ever ran. This fake is
        // neither reference class and is not either reference enum member, and it must still be
        // recognised purely for declaring the interface.
        var registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[] { new FakeTargetedHandler(CustomFieldValueType.Text) }
        );

        registry.OwnsTargetEntityType(CustomFieldValueType.Text).Should().BeTrue();
        registry
            .ResolveTargetEntityType(CustomFieldValueType.Text, null)
            .Should()
            .Be("fake.target");
        registry
            .NormalizeTargetEntityType(CustomFieldValueType.Text, "anything", _l)
            .Value.Should()
            .Be("fake.target");
    }

    /// <summary>
    /// Stands in for a future targeted value type that is neither reference class — the only way to
    /// prove <see cref="ReferenceTargetOwnership"/> reads the capability rather than the identity,
    /// since the two real handlers agree with either formulation.
    /// </summary>
    private sealed class FakeTargetedHandler : IValueTypeHandler, IEntityTargetedValueTypeHandler
    {
        public FakeTargetedHandler(CustomFieldValueType type) => Type = type;

        public CustomFieldValueType Type { get; }

        public ValueTypeDescriptor Descriptor =>
            new(
                LabelKey: "customField.valueTypes.fake",
                BadgeVariant: "default",
                HasPlaceholder: true,
                HasOptions: false,
                FieldConfigType: "server-select"
            );

        public (object?, bool) Parse(object? raw) => (raw, true);

        public bool IsEmpty(object? scalar) => scalar is null;

        public Result<object?> Validate(object? scalar, CustomField definition) => scalar;

        public void Write(object? validatedScalar, ValueColumnWriter columns) { }

        public object? Project(ValueColumnReader columns) => null;

        public Result<string?> NormalizeTargetEntityTypeKey(string? submittedTargetEntityTypeKey) =>
            Result.Success<string?>("fake.target");

        public string? ResolveTargetEntityTypeKey(string? configuredTargetEntityTypeKey) =>
            "fake.target";
    }
}
