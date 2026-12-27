using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace CustomFields.Application.Tests.Commands;

/// <summary>
/// Wave 4. The reference write gate, exercised through the COMMAND HANDLER rather than through the
/// value-type handler directly — and that distinction is the entire reason this file exists.
///
/// <para>
/// <c>EntityReferenceValueTypeHandlerTests</c> already proves that
/// <c>ValidateReferenceAsync</c> refuses a target the caller cannot read. What it cannot prove is that
/// anything ever CALLS it. The authorization lives behind an optional interface, so deleting the
/// <c>if (handler is IReferenceValidatingValueTypeHandler …)</c> block from
/// <see cref="SaveEntityCustomFieldValuesCommandHandler"/> leaves every other test in this solution
/// green while restoring the exact hole the gate exists to close: a caller storing a pointer to a
/// record they may not read, and reading its name back through the resolve endpoint afterwards. A
/// check nothing invokes is decoration, so this file invokes it the way production does.
/// </para>
///
/// <para>
/// The registry is built with the REAL <see cref="EntityReferenceValueTypeHandler"/>, not a stand-in
/// implementing the marker interface, for the same reason the sibling save tests use real value-type
/// handlers: a fake would only assert that the handler calls what the test told it to call.
/// </para>
///
/// <para>
/// WAVE 3.4 FOLLOW-UP: THE CALL SITE'S OWN ARGUMENT, CAPTURED. Everything above proves the gate is
/// reached at all. It says nothing about what the ONE call site
/// (<see cref="SaveEntityCustomFieldValuesCommandHandler.Handle"/>'s
/// <c>new ReferenceOwnerContext(entityType.Key, ownerId)</c>) actually hands the validator — and a
/// mutation of that exact line (swap <c>ownerId</c> for an unrelated <c>Guid</c>) left the whole
/// solution green until the tests below existed, because nothing before them drove a
/// <see cref="FileValueTypeHandler"/> field through this handler at all. Those tests
/// (<c>Save_Should…MediaReference…</c>) run the REAL <see cref="FileValueTypeHandler"/> — including
/// its real owner-pair fence — through a thin recording decorator
/// (<see cref="CapturingFileValueTypeHandler"/>) that changes nothing about the validation, only
/// records the <see cref="ReferenceOwnerContext"/> it was handed, so the assertion is on the exact
/// value the call site constructed rather than on an outcome a wrong value could still coincidentally
/// produce. See <see cref="MediaReferenceOwnerFenceTests"/> for the fence's OWN exhaustive behaviour
/// (every accept/refuse shape, called directly) — this file's media cases exist only to prove that
/// handler is reachable through the real save path with the real argument, not to re-prove the fence
/// itself.
/// </para>
/// </summary>
public sealed class SaveEntityCustomFieldValues_ReferenceGateTests
{
    private const string OwnerTypeKey = "contacts.person";
    private const string TargetTypeKey = "hrms.staff-member";
    private const string MediaKey = "media.file";

    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityTypeRegistry _entityTypes =
        new Core.Application.Services.EntityTypeRegistry();
    private readonly IEntityExistenceRegistry _existence =
        Substitute.For<IEntityExistenceRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IFieldVersionRepository _fieldVersions =
        Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions =
        Substitute.For<IFieldOptionRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues =
        Substitute.For<IEntityFieldValueRepository>();
    private readonly IEntityFieldValueOptionRepository _entityFieldValueOptions =
        Substitute.For<IEntityFieldValueOptionRepository>();
    private readonly IFieldVisibilityRuleLoader _visibilityRules =
        Substitute.For<IFieldVisibilityRuleLoader>();
    private readonly IEntityReadAuthorizer _readAuthorizer =
        Substitute.For<IEntityReadAuthorizer>();
    private readonly IMediaFileOwnershipReader _mediaFiles =
        Substitute.For<IMediaFileOwnershipReader>();

    private readonly SaveEntityCustomFieldValuesCommandHandler _handler;
    private readonly CapturingFileValueTypeHandler _fileHandlerSpy;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid TargetId = Guid.NewGuid();
    private static readonly Guid DefinitionId = Guid.NewGuid();
    private static readonly Guid FileDefinitionId = Guid.NewGuid();

    public SaveEntityCustomFieldValues_ReferenceGateTests()
    {
        _entityTypes.Register(OwnerTypeKey, "Contacts", "Contact Person", "الشخص", "person-profiles");
        _entityTypes.Register(TargetTypeKey, "Hrms", "Staff Member", "الموظف", "staff-members");
        // Registered exactly as MediaEntityTypeCatalog registers it (see MediaReferenceOwnerFenceTests'
        // own harness) -- the "medias" permission resource and no frontend screen -- so the allowlist
        // and the inherited read gate run against the real registration shape.
        _entityTypes.Register(
            MediaKey,
            "Media",
            "Media File",
            "ملف الوسائط",
            "medias",
            hasFrontendScreen: false
        );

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

        // Echoes the key back as the "message" and records the args, matching
        // MediaReferenceHarness's own localizer -- needed here (and not before) because the new media
        // tests below assert on the exact locale key a refusal raises, not merely on its ErrorCodes.
        _l[Arg.Any<string>()].Returns(c => c.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(c => c.ArgAt<string>(0));

        var realFileHandler = new FileValueTypeHandler(
            _l,
            _entityTypes,
            _idEncryption,
            _readAuthorizer,
            _mediaFiles
        );
        _fileHandlerSpy = new CapturingFileValueTypeHandler(realFileHandler);

        var registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new EntityReferenceValueTypeHandler(
                    _l,
                    _entityTypes,
                    _idEncryption,
                    _readAuthorizer
                ),
                _fileHandlerSpy,
            }
        );

        _handler = new SaveEntityCustomFieldValuesCommandHandler(
            _definitions,
            _values,
            _entityTypes,
            _existence,
            _currentUser,
            _idEncryption,
            _unitOfWork,
            _l,
            _fieldVersions,
            _fieldOptions,
            _entityFieldValues,
            _entityFieldValueOptions,
            registry,
            NullLogger<SaveEntityCustomFieldValuesCommandHandler>.Instance,
            new CustomFieldRestrictionResolver(
                _currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            _visibilityRules,
            new FieldVisibilityEvaluator()
        );

        // The caller may update this owner record: the OWNER-side gate passes. Everything this file
        // asserts is therefore about the TARGET-side gate, which is the point -- permission to edit
        // the record holding the reference is not permission to point it anywhere.
        _currentUser.HasPermission("person-profiles.update").Returns(true);
        _currentUser.TenantId.Returns(TenantId);
        _currentUser.EffectiveTenantId.Returns(TenantId);
        _existence
            .ExistsAsync(OwnerTypeKey, OwnerId, TenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        _definitions
            .GetActiveByEntityTypeAsync(OwnerTypeKey, Arg.Any<CancellationToken>())
            .Returns(
                new List<CustomField>
                {
                    new()
                    {
                        Id = DefinitionId,
                        EntityTypeKey = OwnerTypeKey,
                        Key = "line_manager",
                        LabelEn = "Line Manager",
                        ValueType = CustomFieldValueType.EntityReference,
                        IsActive = true,
                    },
                    new()
                    {
                        Id = FileDefinitionId,
                        EntityTypeKey = OwnerTypeKey,
                        Key = "medical_certificate",
                        LabelEn = "Medical Certificate",
                        ValueType = CustomFieldValueType.File,
                        IsActive = true,
                    },
                }
            );
        _values
            .GetByOwnerAsync(OwnerTypeKey, OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<CustomFieldValue>());

        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption>());
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());
        _entityFieldValueOptions
            .GetByEntityFieldValueIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<EntityFieldValueOption>());
    }

    private SaveEntityCustomFieldValuesCommand Command(object? value) =>
        new(
            OwnerTypeKey,
            "enc:" + OwnerId,
            new Dictionary<string, object?> { ["line_manager"] = value }
        );

    private static EntityReferenceInput Reference(Guid targetId) =>
        new(TargetTypeKey, "enc:" + targetId);

    /// <summary>A command against an arbitrary field key, for the medical_certificate (File) cases below
    /// -- <see cref="Command"/> is fixed to line_manager and left untouched by this addition.</summary>
    private SaveEntityCustomFieldValuesCommand CommandFor(string fieldKey, object? value) =>
        new(OwnerTypeKey, "enc:" + OwnerId, new Dictionary<string, object?> { [fieldKey] = value });

    private static EntityReferenceInput MediaReference(Guid mediaFileId) =>
        new(MediaKey, "enc:" + mediaFileId);

    [Fact]
    public async Task Save_ShouldRefuseAReferenceToARecordTheCallerCannotRead()
    {
        // THE TEST THAT KILLS DELETING THE GATE FROM THE COMMAND HANDLER. The caller may update this
        // contact person -- that gate passed in the constructor -- but may not read the staff member
        // they are pointing at.
        _readAuthorizer
            .CanReadAsync(TargetTypeKey, TargetId, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(Command(Reference(TargetId)), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        // Nothing was written, and the refusal is the whole request: a half-applied save that stored
        // every other field but silently dropped this one would be worse than either outcome.
        await _values
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomFieldValue>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Save_ShouldStoreTheTargetPair_WhenTheCallerMayReadTheTarget()
    {
        CustomFieldValue? written = null;
        _readAuthorizer
            .CanReadAsync(TargetTypeKey, TargetId, Arg.Any<CancellationToken>())
            .Returns(true);
        await _values.AddAsync(
            Arg.Do<CustomFieldValue>(v => written = v),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(Command(Reference(TargetId)), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        written.Should().NotBeNull();
        written!.ValueTargetEntityTypeKey.Should().Be(TargetTypeKey);
        // The DECRYPTED id in the column: the database has to hold a real foreign key that another
        // module's rows can be joined to, not the opaque wire string.
        written.ValueTargetEntityId.Should().Be(TargetId);
    }

    [Fact]
    public async Task Save_ShouldNotAuthorizeAnythingWhenTheReferenceIsBeingCleared()
    {
        // Clearing a reference must not require permission on whatever it used to point at -- an
        // user who lost access to Hrms must still be able to blank the field rather than being
        // locked out of saving the record at all. The gate sits inside the not-empty branch, and this
        // is what pins it there.
        var result = await _handler.Handle(Command(null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _readAuthorizer
            .DidNotReceive()
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Save_ShouldRefuseAnUnregisteredTargetTypeBeforeAuthorizingAnything()
    {
        // Ordering, pinned. An unregistered key has no permission resource, so there is nothing for
        // the authorization step to hold the caller to -- reaching it at all would mean authorizing
        // against a resource string built from unvalidated input.
        var result = await _handler.Handle(
            Command(new EntityReferenceInput("not.a.registered.key", "enc:" + TargetId)),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.UnknownEntityType);
        await _readAuthorizer
            .DidNotReceive()
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    // ── Wave 3.4 follow-up: the SAME gate, driven through a media (File) field ───────────────────
    //
    // Everything above proves the command handler calls ValidateReferenceAsync at all, using the
    // general-purpose EntityReferenceValueTypeHandler. The three tests below prove the ONE call site
    // also composes correctly with FileValueTypeHandler's owner-pair fence — the thing
    // MediaReferenceOwnerFenceTests cannot see, since it calls that handler directly rather than
    // through SaveEntityCustomFieldValuesCommandHandler.Handle.

    [Fact]
    public async Task Save_ShouldPassTheDecryptedOwnerIdAndTheRegistryCanonicalKey_IntoTheReferenceValidator()
    {
        // THE MUTATION THIS KILLS: SaveEntityCustomFieldValuesCommandHandler.cs's
        // `new ReferenceOwnerContext(entityType.Key, ownerId)` replaced with anything else -- the
        // reviewer's own exact repro was swapping `ownerId` for `Guid.NewGuid()`. An OUTCOME-only
        // assertion (accepted/refused) is weaker than it looks here: it happens to also catch THAT
        // specific mutation (a random id will not match the stored file's real owner), but it cannot
        // tell a correct owner id from a different, still-wrong one that coincidentally satisfies the
        // fence too. Capturing the actual ReferenceOwnerContext and asserting on its two fields is what
        // closes that gap, per the review finding.
        var fileId = Guid.NewGuid();
        _mediaFiles
            .GetAsync(fileId, Arg.Any<CancellationToken>())
            .Returns(new MediaFileDescriptor(OwnerTypeKey, OwnerId, "application/pdf"));
        _readAuthorizer.CanReadAsync(MediaKey, fileId, Arg.Any<CancellationToken>()).Returns(true);

        var result = await _handler.Handle(
            CommandFor("medical_certificate", MediaReference(fileId)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _fileHandlerSpy.CapturedOwner.Should().NotBeNull();
        // The DECRYPTED id -- "enc:" is a transparent, reversible stand-in in this harness for exactly
        // this reason: a context still carrying the encrypted wire string, or any Guid other than the
        // record actually being saved, would show up here directly rather than being laundered by a
        // fence that happens to also refuse it.
        _fileHandlerSpy.CapturedOwner!.EntityId.Should().Be(OwnerId);
        // entityType.Key -- resolved by IEntityTypeRegistry.Get at the top of Handle -- never
        // request.EntityTypeKey's raw string. The two are equal in THIS harness because the command is
        // already submitted in canonical casing; the fence's own case-insensitive comparison
        // (MediaReferenceOwnerFenceTests.Fence_ShouldMatchTheOwnerEntityTypeCaseInsensitively) is what
        // makes a casing difference here a non-issue for the write outcome, so this assertion's job is
        // narrower and deliberately so: pin that the OWNER's key is what travels, not a typo or the
        // TARGET's key.
        _fileHandlerSpy.CapturedOwner!.EntityTypeKey.Should().Be(OwnerTypeKey);
    }

    [Fact]
    public async Task Save_ShouldRefuseAMediaFileOwnedByADifferentRecord_ThroughTheRealSavePath()
    {
        // MediaReferenceOwnerFenceTests.Fence_ShouldRefuseAFileOwnedByADifferentRecordOfTheSameType
        // already proves FileValueTypeHandler itself refuses this shape, called directly with a
        // hand-built ReferenceOwnerContext. This proves the same refusal survives being reached the
        // way production reaches it -- through Handle's own call site -- and that the whole request
        // still fails atomically rather than saving every other field.
        var fileId = Guid.NewGuid();
        var someoneElsesRecordId = Guid.NewGuid();
        _mediaFiles
            .GetAsync(fileId, Arg.Any<CancellationToken>())
            .Returns(
                new MediaFileDescriptor(OwnerTypeKey, someoneElsesRecordId, "application/pdf")
            );
        _readAuthorizer.CanReadAsync(MediaKey, fileId, Arg.Any<CancellationToken>()).Returns(true);

        var result = await _handler.Handle(
            CommandFor("medical_certificate", MediaReference(fileId)),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("customFields.values.mediaReferenceOwnerMismatch");
        await _values
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomFieldValue>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Save_ShouldCheckOwnerExistence_BeforeTheMediaFenceEverReadsTheDatabase()
    {
        // FileValueTypeHandler's own doc comment treats "the save handler has already
        // existence-checked this record against ICurrentUser.EffectiveTenantId" as a PREMISE the
        // fence leans on, not background colour -- move the existence check (Handle's
        // _existence.ExistsAsync call) after the per-field loop, or move the loop ahead of it, and the
        // fence could be asked to compare against an owner id nobody has confirmed exists in the
        // caller's tenant at all.
        //
        // WHAT THIS CAN AND CANNOT OBSERVE. A black-box test only sees calls made to substitutes, so it
        // can pin that _existence.ExistsAsync is called and answered before _mediaFiles.GetAsync -- the
        // fence's own database read -- is ever reached; that is the one part of the ordering claim with
        // an observable side effect on this harness. It cannot detect a mutation that only reorders
        // where the ReferenceOwnerContext's arguments are computed (e.g. reading entityType.Key into a
        // local one statement earlier) without changing when any substitute is actually called --
        // there is no test-visible signal for that half, and none is claimed here.
        var fileId = Guid.NewGuid();
        _mediaFiles
            .GetAsync(fileId, Arg.Any<CancellationToken>())
            .Returns(new MediaFileDescriptor(OwnerTypeKey, OwnerId, "application/pdf"));
        _readAuthorizer.CanReadAsync(MediaKey, fileId, Arg.Any<CancellationToken>()).Returns(true);

        await _handler.Handle(
            CommandFor("medical_certificate", MediaReference(fileId)),
            CancellationToken.None
        );

        Received.InOrder(() =>
        {
            _existence.ExistsAsync(OwnerTypeKey, OwnerId, TenantId, Arg.Any<CancellationToken>());
            _mediaFiles.GetAsync(fileId, Arg.Any<CancellationToken>());
        });
    }
}

/// <summary>
/// Wave 3.4 follow-up. A thin recording decorator around a REAL <see cref="FileValueTypeHandler"/> --
/// every member delegates straight through unchanged, so the fence, the inherited read gate, and every
/// other check in the base class run exactly as production does. The only addition is remembering the
/// <see cref="ReferenceOwnerContext"/> the command handler actually constructed and handed to
/// <see cref="ValidateReferenceAsync"/>, which an outcome-only assertion (accepted/refused) cannot
/// stand in for -- see <see cref="SaveEntityCustomFieldValues_ReferenceGateTests.Save_ShouldPassTheDecryptedOwnerIdAndTheRegistryCanonicalKey_IntoTheReferenceValidator"/>
/// for why.
///
/// <para>
/// NOT AN NSubstitute PARTIAL SUBSTITUTE, because it cannot be one: <see cref="FileValueTypeHandler"/>
/// is <c>sealed</c> (deliberately -- File and Image are siblings, not an inheritance chain), and
/// <c>Substitute.ForPartsOf&lt;T&gt;</c> requires a proxyable, non-sealed class. Hand-writing the
/// delegation is the plain alternative that keeps the class sealed and still lets a test observe one
/// argument without touching how it is validated.
/// </para>
/// </summary>
internal sealed class CapturingFileValueTypeHandler
    : IValueTypeHandler,
        IReferenceValidatingValueTypeHandler
{
    private readonly FileValueTypeHandler _inner;

    internal CapturingFileValueTypeHandler(FileValueTypeHandler inner) => _inner = inner;

    /// <summary>The <see cref="ReferenceOwnerContext"/> from the most recent call, or null before one
    /// has happened. One field, not a list -- every test using this spy makes exactly one save call.</summary>
    internal ReferenceOwnerContext? CapturedOwner { get; private set; }

    public CustomFieldValueType Type => _inner.Type;
    public ValueTypeDescriptor Descriptor => _inner.Descriptor;

    public (object? Scalar, bool WasExtractable) Parse(object? raw) => _inner.Parse(raw);

    public bool IsEmpty(object? scalar) => _inner.IsEmpty(scalar);

    public Result<object?> Validate(object? scalar, CustomField definition) =>
        _inner.Validate(scalar, definition);

    public void Write(object? validatedScalar, ValueColumnWriter columns) =>
        _inner.Write(validatedScalar, columns);

    public object? Project(ValueColumnReader columns) => _inner.Project(columns);

    public Task<Result<object?>> ValidateReferenceAsync(
        object? validatedScalar,
        CustomField definition,
        ReferenceOwnerContext owner,
        CancellationToken ct
    )
    {
        CapturedOwner = owner;
        return _inner.ValidateReferenceAsync(validatedScalar, definition, owner, ct);
    }
}
