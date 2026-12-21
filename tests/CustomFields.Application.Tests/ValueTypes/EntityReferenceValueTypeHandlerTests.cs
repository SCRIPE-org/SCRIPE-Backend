using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 4. The reference type's own tests, covering the decisions this type had to make and the
/// checks that make it safe:
///
/// <list type="number">
///   <item>the write gate refuses an entity type that is not registered — the check that must come
///         first, because an unregistered key has no permission resource for the next check to use;</item>
///   <item>the write gate refuses a target the caller may not read — the check without which the
///         feature is an exfiltration primitive, since storing a pointer to data is a deferred read
///         of it;</item>
///   <item>the id round-trips encrypted in both directions, and never appears raw on the wire;</item>
///   <item>a read of a reference whose target has since been deleted still returns the reference,
///         never null — because null is what "never filled in" looks like, and the two have
///         different fixes.</item>
/// </list>
///
/// <para>
/// <see cref="IEntityTypeRegistry"/> is the REAL <see cref="EntityTypeRegistry"/>, not a substitute:
/// it is an in-memory dictionary with no I/O, registration is one line, and using the real one means
/// the canonical-casing behaviour this handler depends on (storing the registry's key rather than the
/// client's string) is genuinely exercised rather than stubbed into always agreeing.
/// <see cref="IEntityReadAuthorizer"/> and <see cref="IIdEncryptionService"/> ARE substituted — the
/// first needs a database behind it and the second needs key material, and both are covered by their
/// own tests elsewhere.
/// </para>
/// </summary>
public class EntityReferenceValueTypeHandlerTests
{
    protected const string StaffKey = "hrms.staff-member";
    protected const string UserKey = "identity.customer-account";
    private const string ThemeKey = "identity.theme";

    protected readonly ILocalizer Localizer = Substitute.For<ILocalizer>();
    protected readonly IEntityTypeRegistry EntityTypes = new EntityTypeRegistry();
    protected readonly IIdEncryptionService IdEncryption = Substitute.For<IIdEncryptionService>();
    protected readonly IEntityReadAuthorizer ReadAuthorizer =
        Substitute.For<IEntityReadAuthorizer>();

    public EntityReferenceValueTypeHandlerTests()
    {
        EntityTypes.Register(StaffKey, "Hrms", "Staff Member", "الموظف", "staff-members");
        EntityTypes.Register(
            UserKey,
            "Identity",
            "Customer Account",
            "حساب العميل",
            "customer-accounts"
        );
        EntityTypes.Register(ThemeKey, "Identity", "Theme", "السمة", "themes");

        // Permissive by default so each test below has to opt IN to the denial it is about, rather
        // than every happy-path test having to remember to grant. The two denial tests set it false
        // explicitly and are the ones that matter.
        ReadAuthorizer
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        // A deliberately transparent, reversible stand-in for real id encryption: the point of these
        // tests is that the handler encrypts on the way out and decrypts on the way in AT ALL, not
        // that the cipher works. "enc:" makes an accidentally-unencrypted id visible in an assertion
        // instead of the two forms being indistinguishable Guids.
        IdEncryption.Encrypt(Arg.Any<Guid>()).Returns(c => "enc:" + c.Arg<Guid>());
        _ = IdEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(c =>
            {
                var raw = c.Arg<string>();
                return
                    raw?.StartsWith("enc:", StringComparison.Ordinal) is true
                    && Guid.TryParse(raw[4..], out var id)
                    ? id
                    : (Guid?)null;
            });
    }

    protected virtual EntityReferenceValueTypeHandler CreateHandler() =>
        new(Localizer, EntityTypes, IdEncryption, ReadAuthorizer);

    protected virtual CustomFieldValueType ExpectedType => CustomFieldValueType.EntityReference;

    /// <summary>The entity-type key this handler is expected to ACCEPT as a target.</summary>
    protected virtual string AllowedKey => StaffKey;

    protected static CustomField Definition(string key = "line_manager") =>
        new() { Key = key, ValueType = CustomFieldValueType.EntityReference };

    /// <summary>
    /// Wave 3.4 widened <c>ValidateReferenceAsync</c> to take the record whose values are being
    /// written. Both types this file covers IGNORE it — a general reference is judged in the absolute,
    /// "may this caller read that row", so the record doing the pointing cannot change the answer —
    /// which is why one fixed, arbitrary-but-well-formed owner serves all four call sites below and why
    /// none of them asserts anything about it.
    ///
    /// <para>
    /// Nothing here is a stand-in for the media types that DO read it. File and Image fence a value to
    /// the record that owns the file, and they have their own test files
    /// (<c>FileValueTypeHandlerTests</c>, <c>ImageValueTypeHandlerTests</c>,
    /// <c>MediaReferenceOwnerFenceTests</c>) rather than re-running this suite — so this member is
    /// deliberately not virtual: there is no subclass that needs to name a different record.
    /// </para>
    /// </summary>
    protected static readonly ReferenceOwnerContext Owner = new(StaffKey, Guid.NewGuid());

    private static JsonElement Json(string raw) => JsonDocument.Parse(raw).RootElement.Clone();

    [Fact]
    public void Type_ShouldBeTheHandlersOwnEnumMember() =>
        CreateHandler().Type.Should().Be(ExpectedType);

    [Fact]
    public void Descriptor_ShouldNotClaimToOwnAnOptionsList()
    {
        // Load-bearing, not cosmetic. HasOptions is what SelectOptionsOwnership reads to decide a type
        // is Select-shaped; declaring true here would REQUIRE a definition-level Options string and
        // route the value through Select's own option-id resolution. See the handler's doc comment.
        CreateHandler().Descriptor.HasOptions.Should().BeFalse();
    }

    [Fact]
    public void Descriptor_ShouldRenderThroughTheExistingServerSelectControl() =>
        CreateHandler().Descriptor.FieldConfigType.Should().Be("server-select");

    // ── Parse ─────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Parse_ShouldReturnNull_ForNullRaw()
    {
        var (scalar, wasExtractable) = CreateHandler().Parse(null);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldReadBothPieces_FromAJsonObject()
    {
        var (scalar, wasExtractable) = CreateHandler()
            .Parse(Json($$"""{"entityTypeKey":"{{StaffKey}}","entityId":"enc:abc"}"""));

        wasExtractable.Should().BeTrue();
        var input = scalar.Should().BeOfTypeAndWhich<EntityReferenceInput>().Subject;
        input.EntityTypeKey.Should().Be(StaffKey);
        input.EncryptedEntityId.Should().Be("enc:abc");
    }

    [Fact]
    public void Parse_ShouldPassThroughADirectlyConstructedInput_ForInProcessCallers()
    {
        var direct = new EntityReferenceInput(StaffKey, "enc:abc");

        var (scalar, wasExtractable) = CreateHandler().Parse(direct);

        wasExtractable.Should().BeTrue();
        scalar.Should().BeSameAs(direct);
    }

    [Theory]
    [InlineData("\"just-a-string\"")]
    [InlineData("42")]
    [InlineData("[\"a\"]")]
    public void Parse_ShouldFailClosed_ForAnyShapeThatIsNotAnObject(string raw)
    {
        // A reference has no single-scalar wire shape at all, so anything but an object is
        // unrepresentable rather than merely invalid -- the same fail-closed posture Currency and
        // MultiSelect take for their own non-scalar payloads.
        var (scalar, wasExtractable) = CreateHandler().Parse(Json(raw));

        wasExtractable.Should().BeFalse();
        scalar.Should().BeNull();
    }

    [Fact]
    public void Parse_ShouldFailClosed_WhenTheIdIsNotAString()
    {
        // No JSON number can ever be an encrypted id. Coercing it would push a guaranteed failure
        // downstream and report it with the wrong message.
        var (_, wasExtractable) = CreateHandler()
            .Parse(Json($$"""{"entityTypeKey":"{{StaffKey}}","entityId":12345}"""));

        wasExtractable.Should().BeFalse();
    }

    // ── IsEmpty ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void IsEmpty_ShouldBeTrue_OnlyWhenBothPiecesAreAbsent()
    {
        var handler = CreateHandler();

        handler.IsEmpty(null).Should().BeTrue();
        handler.IsEmpty(new EntityReferenceInput(null, null)).Should().BeTrue();
        handler.IsEmpty(new EntityReferenceInput("  ", "  ")).Should().BeTrue();
    }

    [Fact]
    public void IsEmpty_ShouldBeFalse_ForAHalfBlankSubmission()
    {
        // Not empty, on purpose: this module never calls Validate when IsEmpty is true, so treating a
        // half-blank reference as empty would silently accept an incomplete value with no error.
        var handler = CreateHandler();

        handler.IsEmpty(new EntityReferenceInput(StaffKey, null)).Should().BeFalse();
        handler.IsEmpty(new EntityReferenceInput(null, "enc:abc")).Should().BeFalse();
    }

    // ── Validate: the synchronous half of the write gate ──────────────────────────────────────

    [Fact]
    public void Validate_ShouldRejectAHalfBlankSubmission()
    {
        var result = CreateHandler()
            .Validate(new EntityReferenceInput(AllowedKey, null), Definition());

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Validate_ShouldRejectAnUnregisteredEntityType()
    {
        // THE FIRST REQUIRED CHECK. An unregistered key has no permission resource behind it, so the
        // authorization gate has nothing to hold the caller to -- which is exactly why this cannot be
        // waved through and cannot be checked later.
        var id = Guid.NewGuid();

        var result = CreateHandler()
            .Validate(new EntityReferenceInput("not.a.registered.key", "enc:" + id), Definition());

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.UnknownEntityType);
    }

    [Fact]
    public void Validate_ShouldRejectAnIdThatDoesNotDecrypt()
    {
        // A stale bookmark or a tampered value must be a clean refusal for this one field, never an
        // exception that fails the caller's entire save.
        var result = CreateHandler()
            .Validate(new EntityReferenceInput(AllowedKey, "not-an-encrypted-id"), Definition());

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public void Validate_ShouldDecryptTheIdAndStoreTheRegistrysCanonicalKey()
    {
        var id = Guid.NewGuid();

        var result = CreateHandler()
            .Validate(
                new EntityReferenceInput(AllowedKey.ToUpperInvariant(), "enc:" + id),
                Definition()
            );

        result.IsSuccess.Should().BeTrue();
        var value = result.Value.Should().BeOfTypeAndWhich<EntityReferenceValue>().Subject;
        value.EntityId.Should().Be(id);
        // The registry's own casing, not the caller's -- so two writes of the same target through
        // differently-cased keys produce the same stored row and the same index entry.
        value.EntityTypeKey.Should().Be(AllowedKey);
    }

    // ── ValidateReferenceAsync: the authorization half of the write gate ──────────────────────

    [Fact]
    public async Task ValidateReferenceAsync_ShouldRejectATargetTheCallerCannotRead()
    {
        // THE CHECK THIS WHOLE FEATURE HANGS ON. Without it, a caller who may edit an Admin but may
        // not read Employees could store an arbitrary Employee id and read the name back through the
        // resolve endpoint. Storing a pointer to data is a deferred read of that data.
        var id = Guid.NewGuid();
        ReadAuthorizer.CanReadAsync(AllowedKey, id, Arg.Any<CancellationToken>()).Returns(false);
        var handler = CreateHandler();

        var validated = handler.Validate(
            new EntityReferenceInput(AllowedKey, "enc:" + id),
            Definition()
        );
        validated.IsSuccess.Should().BeTrue();

        var authorized = await handler.ValidateReferenceAsync(
            validated.Value,
            Definition(),
            Owner,
            default
        );

        authorized.IsFailure.Should().BeTrue();
        authorized.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task ValidateReferenceAsync_ShouldAuthorizeAgainstTheTARGETsTypeAndId()
    {
        // Not merely "some authorization ran". The caller must be held to the entity type and row
        // they are pointing AT -- a gate that passed the owner's type, or any constant, would satisfy
        // the denial test above while authorizing entirely the wrong thing.
        var id = Guid.NewGuid();
        var handler = CreateHandler();

        var validated = handler.Validate(
            new EntityReferenceInput(AllowedKey, "enc:" + id),
            Definition()
        );
        await handler.ValidateReferenceAsync(validated.Value, Definition(), Owner, default);

        await ReadAuthorizer.Received(1).CanReadAsync(AllowedKey, id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ValidateReferenceAsync_ShouldReturnTheValueUnchanged_WhenPermitted()
    {
        var id = Guid.NewGuid();
        var handler = CreateHandler();
        var validated = handler.Validate(
            new EntityReferenceInput(AllowedKey, "enc:" + id),
            Definition()
        );

        var authorized = await handler.ValidateReferenceAsync(
            validated.Value,
            Definition(),
            Owner,
            default
        );

        authorized.IsSuccess.Should().BeTrue();
        authorized.Value.Should().BeSameAs(validated.Value);
    }

    [Fact]
    public async Task ValidateReferenceAsync_ShouldFailClosed_ForAnUnvalidatedShape()
    {
        // Only reachable if a caller skips Validate. It must not be treated as "nothing to authorize".
        var authorized = await CreateHandler()
            .ValidateReferenceAsync("some string", Definition(), Owner, default);

        authorized.IsFailure.Should().BeTrue();
    }

    // ── Write / Project: storage and the encrypted round trip ─────────────────────────────────

    [Fact]
    public void Write_ShouldSetTheTargetPairAndNullEveryOtherColumn()
    {
        var id = Guid.NewGuid();
        string? text = "x";
        decimal? number = 1m;
        bool? boolean = true;
        DateTime? date = DateTime.UtcNow;
        DateOnly? dateOnly = new(2020, 1, 1);
        string? timeZoneId = "x";
        string? longText = "x";
        string? currencyCode = "x";
        string? targetKey = null;
        Guid? targetId = null;

        CreateHandler()
            .Write(
                new EntityReferenceValue(AllowedKey, id),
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

        targetKey.Should().Be(AllowedKey);
        targetId.Should().Be(id);
        text.Should().BeNull();
        number.Should().BeNull();
        boolean.Should().BeNull();
        date.Should().BeNull();
        dateOnly.Should().BeNull();
        timeZoneId.Should().BeNull();
        longText.Should().BeNull();
        currencyCode.Should().BeNull();
    }

    [Fact]
    public void WriteThenProject_ShouldRoundTripTheIdThroughEncryption()
    {
        // The full wire round trip: an encrypted id in, a decrypted Guid stored, the SAME id encrypted
        // back out. The assertion on the stored column is the load-bearing half -- it is what proves
        // the database holds a real foreign id and not an opaque blob nothing else can join to.
        var id = Guid.NewGuid();
        var handler = CreateHandler();
        string? targetKey = null;
        Guid? targetId = null;

        var validated = handler.Validate(
            new EntityReferenceInput(AllowedKey, "enc:" + id),
            Definition()
        );
        handler.Write(validated.Value, Writer(v => targetKey = v, v => targetId = v));

        targetId.Should().Be(id);

        var projected = handler.Project(Reader(targetKey, targetId));

        var projection = projected.Should().BeOfTypeAndWhich<EntityReferenceProjection>().Subject;
        projection.EntityTypeKey.Should().Be(AllowedKey);
        projection.EntityId.Should().Be("enc:" + id);
        // And never the raw Guid: a client must not be able to read another module's primary key off
        // a values response.
        projection.EntityId.Should().NotBe(id.ToString());
    }

    [Fact]
    public void Project_ShouldStillReturnTheReference_WhenTheTargetHasBeenDeleted()
    {
        // THE DANGLING-REFERENCE DECISION, at the projection layer. Nothing propagates a delete into
        // these columns -- there is no cross-module FK and no delete-event subscriber -- so a stored
        // reference routinely outlives its target. Project cannot know that (it sees two columns), and
        // must NOT invent a null: null is indistinguishable from "this field was never filled in", and
        // the two have completely different fixes. It reports what is stored; whether the target still
        // exists is the resolve path's answer, and it distinguishes gone from forbidden.
        var id = Guid.NewGuid();

        var projected = CreateHandler().Project(Reader(AllowedKey, id));

        projected.Should().NotBeNull();
        projected
            .Should()
            .BeOfTypeAndWhich<EntityReferenceProjection>()
            .Which.EntityId.Should()
            .Be("enc:" + id);
    }

    [Fact]
    public void Project_ShouldReturnNull_WhenNoReferenceWasEverStored()
    {
        CreateHandler().Project(Reader(null, null)).Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Project_ShouldReturnNull_ForAHalfPopulatedRow(bool keyPresent)
    {
        // Unreachable through Write, so this can only mean out-of-band corruption. A half reference
        // cannot be resolved, rendered or repaired by any caller, so the only honest report is that
        // there is nothing usable here -- not a projection with a missing half that a client would
        // then try to resolve.
        var reader = keyPresent ? Reader(AllowedKey, null) : Reader(null, Guid.NewGuid());

        CreateHandler().Project(reader).Should().BeNull();
    }

    private static ValueColumnWriter Writer(Action<string?> setKey, Action<Guid?> setId) =>
        new(
            _ => { },
            _ => { },
            _ => { },
            _ => { },
            _ => { },
            _ => { },
            _ => { },
            _ => { },
            setKey,
            setId
        );

    private static ValueColumnReader Reader(string? key, Guid? id) =>
        new(null, null, null, null, null, null, null, null, key, id);
}
