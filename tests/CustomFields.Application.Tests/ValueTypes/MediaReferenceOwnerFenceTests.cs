using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.4. The OWNER-PAIR FENCE — the one check that makes <c>media.file</c> a legal reference
/// target at all — driven through BOTH media handlers, because the fence is shared production code
/// (<c>MediaReferenceOwnership.ResolveOwnedFileAsync</c>, internal, so it is reachable only through
/// the two handlers that compose it) and a regression that reached only one of them would still be a
/// cross-tenant hole in half the product.
///
/// <para>
/// WHY THE FENCE IS THE SECURITY-LOAD-BEARING CHECK AND THE INHERITED READ GATE IS NOT ENOUGH.
/// <c>MediaFile.TenantId</c> is nullable and <c>BaseDbContext.ApplyTenantFilters</c> builds
/// <c>TenantId == null || TenantId == CurrentTenantId</c>, so a tenant-global media row — a branding
/// logo, anything uploaded with no tenant context — is visible through the ambient filter to every
/// tenant. <see cref="IEntityReadAuthorizer.CanReadAsync"/> resolves its target through
/// <see cref="IEntityExistenceRegistry"/> with <c>tenantId: null</c> and leans on that same filter,
/// so it authorizes the <c>medias</c> resource and proves the row resolves without answering the
/// tenancy question. Requiring the file's owner pair to BE the record being written is what answers
/// it: a tenant-global file has a null owner pair and matches no record, and a foreign tenant's file
/// can only match if its owner pair names a record in the caller's own tenant, which the save handler
/// has already existence-checked. So these are not "extra validation" tests — each refusal below is a
/// cross-tenant write that does not happen.
/// </para>
///
/// <para>
/// WHAT IS COVERED HERE, EXHAUSTIVELY, EACH CASE AGAINST BOTH HANDLERS:
/// </para>
/// <list type="number">
///   <item>owner pair equal to the record being written — ACCEPTED, and the value returned unchanged;</item>
///   <item>owned by a DIFFERENT record of the SAME entity type — refused;</item>
///   <item>owned by the same id under a DIFFERENT entity type — refused;</item>
///   <item>null <c>OwnerEntityTypeKey</c> (the tenant-global / library file) — refused;</item>
///   <item>null <c>OwnerEntityId</c> — refused;</item>
///   <item>blank-but-not-null <c>OwnerEntityTypeKey</c> — refused;</item>
///   <item>BOTH sides of the owner key blank — refused; the only case in which the blank check
///         changes an outcome, and therefore the only one that makes it load-bearing;</item>
///   <item>the port returning null (not found OR not visible, indistinguishably) — refused as
///         not-found, with a message that says no more than that;</item>
///   <item>the mismatch refusal disclosing NOTHING about who really owns the file — asserted on the
///         message AND on the arguments handed to the localizer, since an interpolated argument is
///         where a helpful owner name would actually leak from;</item>
///   <item>owner entity-type comparison case-insensitive, canonical key versus differently-cased
///         stored key — ACCEPTED;</item>
///   <item>the inherited read gate refusing FIRST, with the media port never consulted at all.</item>
/// </list>
///
/// <para>
/// NOT COVERED HERE, DELIBERATELY, AND WHERE IT LIVES INSTEAD. Image's content-type check is in
/// <see cref="ImageValueTypeHandlerTests"/> (including that it runs strictly AFTER this fence, so the
/// handler never reports what kind of file an id points at unless the caller already owns it); the
/// allowlist and Descriptor pins are in each handler's own file; the five synchronous checks in
/// <see cref="EntityReferenceValueTypeHandler.Validate"/> are the base type's own suite's subject and
/// are exercised here only incidentally, by having to produce a validated value before the fence can
/// run. That <c>SaveEntityCustomFieldValuesCommandHandler</c> passes the REGISTRY-CANONICAL owner key
/// and the DECRYPTED owner id into <see cref="ReferenceOwnerContext"/> is likewise not this file's
/// job — it lives in
/// <c>SaveEntityCustomFieldValues_ReferenceGateTests.Save_ShouldPassTheDecryptedOwnerIdAndTheRegistryCanonicalKey_IntoTheReferenceValidator</c>,
/// which drives the REAL <see cref="FileValueTypeHandler"/> through the actual command-handler call
/// site (via a recording decorator, since the handler is sealed) and asserts on the captured context
/// itself, not merely on the outcome — the fence proved here is only as good as that call site.
/// </para>
///
/// <para>
/// THIS SUITE DOES NOT INHERIT <see cref="EntityReferenceValueTypeHandlerTests"/>, unlike
/// <see cref="UserReferenceValueTypeHandlerTests"/> which re-runs that whole suite against its
/// subject. Two concrete reasons, not a preference. First, that suite asserts
/// <c>Descriptor.FieldConfigType == "server-select"</c> in a non-virtual test, and both media types
/// deliberately declare their own new control key — re-running it would fail on a difference that is
/// the point of the wave. Second, its harness has no <see cref="IMediaFileOwnershipReader"/>, so
/// every one of its <c>ValidateReferenceAsync</c> happy paths would be refused by the fence rather
/// than by anything it is testing. Making it re-runnable means editing it, which this wave's file
/// ownership does not permit. So the harness below reproduces its substitution style exactly — the
/// REAL <see cref="EntityTypeRegistry"/>, a transparent <c>"enc:"</c> stand-in for id encryption, a
/// permissive-by-default read authorizer each test opts out of — and the inherited behaviour that
/// actually matters to these types is re-asserted explicitly in the two per-handler files rather
/// than assumed.
/// </para>
/// </summary>
public sealed class MediaReferenceOwnerFenceTests
{
    private readonly MediaReferenceHarness _h = new();

    // ── The fence accepts ─────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task Fence_ShouldAcceptAFileOwnedByTheRecordBeingWritten(
        MediaReferenceHandlerKind kind
    )
    {
        // The only shape that is allowed through, and it is asserted to return the SAME instance the
        // synchronous half produced -- not merely "success". A fence that succeeded while substituting
        // some other value would persist something nobody validated.
        var fileId = Guid.NewGuid();
        _h.StoreFile(fileId, MediaReferenceHarness.StaffKey, MediaReferenceHarness.RecordId);

        var (handler, validated) = _h.Validated(kind, fileId);
        var result = await handler.ValidateReferenceAsync(
            validated,
            _h.Definition(kind),
            _h.Owner,
            default
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(validated);
    }

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task Fence_ShouldMatchTheOwnerEntityTypeCaseInsensitively(
        MediaReferenceHandlerKind kind
    )
    {
        // The owner key on the CONTEXT is the registry's canonical casing (the save handler resolves it
        // through IEntityTypeRegistry). The key stored on a media row need not be: a row written before
        // that normalization existed, or by a path that stored a caller's string, can differ in case
        // only. Refusing over that would be refusing over nothing, and would look to an operator
        // exactly like the cross-tenant refusal -- the one message that must mean only one thing.
        var fileId = Guid.NewGuid();
        _h.StoreFile(
            fileId,
            MediaReferenceHarness.StaffKey.ToUpperInvariant(),
            MediaReferenceHarness.RecordId
        );

        var (handler, validated) = _h.Validated(kind, fileId);
        var result = await handler.ValidateReferenceAsync(
            validated,
            _h.Definition(kind),
            _h.Owner,
            default
        );

        result.IsSuccess.Should().BeTrue();
    }

    // ── The fence refuses ─────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task Fence_ShouldRefuseAFileOwnedByADifferentRecordOfTheSameType(
        MediaReferenceHandlerKind kind
    )
    {
        // The id half of the pair, isolated: same entity type, different row. This is the case a check
        // that compared only the TYPE would wave through, and it is the ordinary shape of the attack --
        // one staff member's medical certificate attached to another staff member's record.
        var fileId = Guid.NewGuid();
        _h.StoreFile(fileId, MediaReferenceHarness.StaffKey, Guid.NewGuid());

        var (handler, validated) = _h.Validated(kind, fileId);
        var result = await handler.ValidateReferenceAsync(
            validated,
            _h.Definition(kind),
            _h.Owner,
            default
        );

        AssertOwnerMismatch(result);
    }

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task Fence_ShouldRefuseAFileOwnedByTheSameIdUnderADifferentEntityType(
        MediaReferenceHandlerKind kind
    )
    {
        // The type half of the pair, isolated: the SAME Guid, owned by identity.customer-account rather than by the
        // staff member being written. A check that compared only the id would wave this through, and
        // ids are not namespaced -- nothing prevents the same Guid existing as a row in two tables, and
        // an attacker who learns one id has learned the other for free.
        var fileId = Guid.NewGuid();
        _h.StoreFile(fileId, MediaReferenceHarness.UserKey, MediaReferenceHarness.RecordId);

        var (handler, validated) = _h.Validated(kind, fileId);
        var result = await handler.ValidateReferenceAsync(
            validated,
            _h.Definition(kind),
            _h.Owner,
            default
        );

        AssertOwnerMismatch(result);
    }

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task Fence_ShouldRefuseAFileWithNoOwnerEntityTypeKey(
        MediaReferenceHandlerKind kind
    )
    {
        // THE TENANT-GLOBAL ROW, and the single most important refusal in this file. A media file with
        // no owning record is precisely what MediaFile.TenantId == null describes -- a row the ambient
        // filter exposes to every tenant. "Belongs to no record" must never be read as "belongs to
        // this one", so a null owner key fails rather than being skipped as "nothing to compare".
        var fileId = Guid.NewGuid();
        _h.StoreFile(fileId, null, MediaReferenceHarness.RecordId);

        var (handler, validated) = _h.Validated(kind, fileId);
        var result = await handler.ValidateReferenceAsync(
            validated,
            _h.Definition(kind),
            _h.Owner,
            default
        );

        AssertOwnerMismatch(result);
    }

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task Fence_ShouldRefuseAFileWithNoOwnerEntityId(MediaReferenceHandlerKind kind)
    {
        // The other half-null. Not producible through MediaFileOwner, so it means out-of-band data --
        // and out-of-band data is exactly what must not be given the benefit of the doubt.
        var fileId = Guid.NewGuid();
        _h.StoreFile(fileId, MediaReferenceHarness.StaffKey, null);

        var (handler, validated) = _h.Validated(kind, fileId);
        var result = await handler.ValidateReferenceAsync(
            validated,
            _h.Definition(kind),
            _h.Owner,
            default
        );

        AssertOwnerMismatch(result);
    }

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task Fence_ShouldRefuseAFileWhoseOwnerEntityTypeKeyIsBlank(
        MediaReferenceHandlerKind kind
    )
    {
        // Whitespace, not null -- a distinct branch, because string.Equals would happily compare " "
        // to the owner key and get a clean false, which LOOKS like the same refusal but for the wrong
        // reason. The blank-check is what makes it the unowned-file refusal rather than a coincidence,
        // and a blank owner key is unowned in every sense that matters here.
        var fileId = Guid.NewGuid();
        _h.StoreFile(fileId, "   ", MediaReferenceHarness.RecordId);

        var (handler, validated) = _h.Validated(kind, fileId);
        var result = await handler.ValidateReferenceAsync(
            validated,
            _h.Definition(kind),
            _h.Owner,
            default
        );

        AssertOwnerMismatch(result);
    }

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task Fence_ShouldRefuseWhenBothSidesOfTheOwnerKeyAreBlank(
        MediaReferenceHandlerKind kind
    )
    {
        // THE CASE THAT MAKES THE BLANK CHECK LOAD-BEARING RATHER THAN DECORATIVE, and the only one
        // that can. Against a well-formed owner the blank check changes no outcome -- " " simply does
        // not equal a real key -- so removing it would look free. It is not: if both sides are blank,
        // a bare string comparison returns TRUE and the fence accepts, which means "belongs to nothing"
        // matching "belongs to nothing" would attach a library file to a record. The owner key is
        // supposed to be a registry-canonical key and never blank, so this is defence in depth against
        // a future caller that builds ReferenceOwnerContext by hand -- exactly the kind of caller the
        // record type's own doc comment warns is only as good as its call site.
        var fileId = Guid.NewGuid();
        _h.StoreFile(fileId, "   ", MediaReferenceHarness.RecordId);
        var blankOwner = new ReferenceOwnerContext("   ", MediaReferenceHarness.RecordId);

        var (handler, validated) = _h.Validated(kind, fileId);
        var result = await handler.ValidateReferenceAsync(
            validated,
            _h.Definition(kind),
            blankOwner,
            default
        );

        AssertOwnerMismatch(result);
    }

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task Fence_ShouldRefuseWhenThePortReportsNothing(MediaReferenceHandlerKind kind)
    {
        // IMediaFileOwnershipReader returns null for "not found OR not visible to this caller",
        // indistinguishably and on purpose, and requires its consumers to fail closed. So this must be
        // a refusal, and it must be the NOT-FOUND message rather than the ownership one: an id that
        // resolves to nothing is not an authorization statement, and reporting it as one would send
        // someone to look at permissions for a stale value.
        var fileId = Guid.NewGuid();
        _h.StoreNothing(fileId);

        var (handler, validated) = _h.Validated(kind, fileId);
        var result = await handler.ValidateReferenceAsync(
            validated,
            _h.Definition(kind),
            _h.Owner,
            default
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        result.Error.Message.Should().Be("customFields.values.mediaReferenceNotFound");
        // And NOT the ownership refusal: the two are different diagnoses with different fixes, and a
        // single shared message would make both useless.
        result.Error.Message.Should().NotBe("customFields.values.mediaReferenceOwnerMismatch");
    }

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task Fence_ShouldRefuseWithoutDisclosingWhoReallyOwnsTheFile(
        MediaReferenceHandlerKind kind
    )
    {
        // The refusal must not answer a question the caller has no permission to ask. Naming the real
        // owner would turn a fence built to stop cross-tenant reads into a cross-tenant read of its
        // own -- "you may not attach this, it belongs to user 3f2a…" is the disclosure, delivered by
        // the guard.
        //
        // ASSERTED ON THE LOCALIZER ARGUMENTS, not only on the message. The message here is the locale
        // key (the harness's localizer echoes it), so a message-only assertion would pass no matter
        // what was interpolated INTO the real translation -- which is exactly where a helpful "owned
        // by {owner}" would be added, and it would be invisible to a test that never looks at the
        // arguments. This inspects every value handed to the localizer for this refusal.
        var fileId = Guid.NewGuid();
        var secretOwnerId = Guid.NewGuid();
        _h.StoreFile(fileId, MediaReferenceHarness.UserKey, secretOwnerId);

        var (handler, validated) = _h.Validated(kind, fileId);
        var result = await handler.ValidateReferenceAsync(
            validated,
            _h.Definition(kind),
            _h.Owner,
            default
        );

        AssertOwnerMismatch(result);

        var disclosed = _h.LocalizedArgumentValues(
            "customFields.values.mediaReferenceOwnerMismatch"
        );
        disclosed
            .Should()
            .NotBeEmpty(
                "the refusal must name the FIELD, so there is at least one argument to inspect -- and an "
                    + "assertion over an empty collection would pass while proving nothing"
            );
        disclosed
            .Should()
            .OnlyContain(v =>
                !v.Contains(secretOwnerId.ToString(), StringComparison.OrdinalIgnoreCase)
            );
        disclosed
            .Should()
            .OnlyContain(v =>
                !v.Contains(MediaReferenceHarness.UserKey, StringComparison.OrdinalIgnoreCase)
            );
        result.Error.Message.Should().NotContain(secretOwnerId.ToString());
        result.Error.Message.Should().NotContain(MediaReferenceHarness.UserKey);
    }

    // ── Ordering: the inherited read gate comes first ─────────────────────────────────────────

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task ReadGate_ShouldRefuseBeforeTheMediaPortIsEverConsulted(
        MediaReferenceHandlerKind kind
    )
    {
        // AN ORDERING REGRESSION HERE WOULD LEAK EXISTENCE. If the fence ran first, a caller with no
        // medias.view permission could submit guessed ids and read the outcomes apart: "not found" for
        // an id that resolves to nothing, "not yours" for one that resolves to somebody's file. That is
        // an enumeration oracle over another tenant's media, built out of two refusal messages.
        //
        // So this asserts BOTH halves: the refusal is the base class's read-gate message (not either
        // fence message), and the port was not called AT ALL. Either assertion alone would survive the
        // regression -- the message could be right while the port had already been queried, and a
        // never-called port proves nothing if the refusal came from somewhere else entirely.
        var fileId = Guid.NewGuid();
        _h.StoreFile(fileId, MediaReferenceHarness.StaffKey, MediaReferenceHarness.RecordId);
        _h.ReadAuthorizer.CanReadAsync(
                MediaReferenceHarness.MediaKey,
                fileId,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var (handler, validated) = _h.Validated(kind, fileId);
        var result = await handler.ValidateReferenceAsync(
            validated,
            _h.Definition(kind),
            _h.Owner,
            default
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Message.Should().Be("customFields.values.referenceTargetNotReadable");
        await _h.MediaFiles.DidNotReceiveWithAnyArgs().GetAsync(Guid.Empty, default);
    }

    [Theory]
    [InlineData(MediaReferenceHandlerKind.File)]
    [InlineData(MediaReferenceHandlerKind.Image)]
    public async Task ReadGate_ShouldStillBeAskedAboutTheMediaFileItself(
        MediaReferenceHandlerKind kind
    )
    {
        // The fence is an ADDITION, never a replacement, and this is the assertion that keeps it one.
        // A subclass that stopped calling base -- because the owner pair "already proves everything" --
        // would drop the medias.view permission check entirely, and every test above would still pass.
        // The authority question must be asked about the TARGET file's own type and id.
        var fileId = Guid.NewGuid();
        _h.StoreFile(fileId, MediaReferenceHarness.StaffKey, MediaReferenceHarness.RecordId);

        var (handler, validated) = _h.Validated(kind, fileId);
        await handler.ValidateReferenceAsync(validated, _h.Definition(kind), _h.Owner, default);

        await _h
            .ReadAuthorizer.Received(1)
            .CanReadAsync(MediaReferenceHarness.MediaKey, fileId, Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// The ownership refusal, asserted on the two properties only IT has: <see cref="ErrorType"/>
    /// Forbidden — an authorization statement, not a shape complaint, which is what routes it to a 403
    /// — AND the ownership locale key. Neither alone would do. The code
    /// (<see cref="ErrorCodes.Forbidden"/>) and the type are shared with the inherited read gate's own
    /// refusal, so a test asserting only those could not tell a working fence from a fence that never
    /// ran while the read gate refused for its own reasons; the message is what names which check
    /// fired.
    /// </summary>
    private static void AssertOwnerMismatch(Result<object?> result)
    {
        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("customFields.values.mediaReferenceOwnerMismatch");
    }
}

/// <summary>
/// Which of the two media reference handlers a case runs against. Public only because xunit's
/// <c>[InlineData]</c> arguments must be at least as accessible as the public test methods that
/// take them.
/// </summary>
public enum MediaReferenceHandlerKind
{
    File,
    Image,
}

/// <summary>
/// Wave 3.4. The shared fixture for the two media reference types, in
/// <see cref="EntityReferenceValueTypeHandlerTests"/>'s substitution style: the REAL
/// <see cref="EntityTypeRegistry"/> (an in-memory dictionary, so the canonical-casing behaviour the
/// handlers depend on is genuinely exercised rather than stubbed into always agreeing), and
/// substitutes only for the three collaborators that need a database, key material, or another
/// module's rows behind them.
///
/// <para>
/// IT LIVES IN THE FENCE'S OWN FILE, beside the suite whose subject is the shared production check,
/// for the same reason <c>MediaReferenceOwnership</c> lives beside the first handler that uses it:
/// one copy, in the file that is about the shared thing. Composition rather than a base test class,
/// so that adding a case here cannot silently re-run against every subject in the other two files —
/// each of those decides for itself what it drives.
/// </para>
///
/// <para>
/// THE LOCALIZER ECHOES THE KEY IT IS ASKED FOR, and separately RECORDS the arguments. Echoing is
/// what lets these tests pin the exact <c>customFields.values.*</c> key each refusal raises, which
/// matters beyond readability: the keys are a contract with the locale resources and the frontend, and
/// a handler that drifted to a near-miss key would otherwise fail nowhere until a user saw a raw key
/// on screen. Recording is what makes the non-disclosure assertion real — see
/// <see cref="MediaReferenceOwnerFenceTests.Fence_ShouldRefuseWithoutDisclosingWhoReallyOwnsTheFile"/>.
/// </para>
/// </summary>
internal sealed class MediaReferenceHarness
{
    internal const string MediaKey = "media.file";
    internal const string StaffKey = "hrms.staff-member";
    internal const string UserKey = "identity.customer-account";

    /// <summary>
    /// The record being written — a staff member with a "medical certificate" field, the shape this
    /// wave was actually asked for. Its entity type is deliberately NOT <c>media.file</c>: an owner
    /// and a target that shared a type would let a fence that compared the wrong pair pass.
    /// </summary>
    internal static readonly Guid RecordId = Guid.NewGuid();

    internal ILocalizer Localizer { get; } = Substitute.For<ILocalizer>();
    internal IEntityTypeRegistry EntityTypes { get; } = new EntityTypeRegistry();
    internal IIdEncryptionService IdEncryption { get; } = Substitute.For<IIdEncryptionService>();
    internal IEntityReadAuthorizer ReadAuthorizer { get; } =
        Substitute.For<IEntityReadAuthorizer>();
    internal IMediaFileOwnershipReader MediaFiles { get; } =
        Substitute.For<IMediaFileOwnershipReader>();

    internal ReferenceOwnerContext Owner { get; } = new(StaffKey, RecordId);

    private readonly List<(string Key, object? Args)> _localized = [];

    internal MediaReferenceHarness()
    {
        // media.file registered exactly as MediaEntityTypeCatalog registers it -- the "medias"
        // permission resource and hasFrontendScreen: false -- so the allowlist and the read gate are
        // exercised against the real registration rather than a convenient one.
        EntityTypes.Register(
            MediaKey,
            "Media",
            "Media File",
            "ملف الوسائط",
            "medias",
            hasFrontendScreen: false
        );
        EntityTypes.Register(StaffKey, "Hrms", "Staff Member", "الموظف", "staff-members");
        EntityTypes.Register(
            UserKey,
            "Identity",
            "Customer Account",
            "حساب العميل",
            "customer-accounts"
        );

        // Permissive by default, so a test has to opt IN to the denial it is about. The ordering test
        // is the one that opts out, and it is the one that matters.
        ReadAuthorizer
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        // A transparent, reversible stand-in: the point is that the handler decrypts on the way in AT
        // ALL, not that the cipher works, and "enc:" makes an accidentally-unencrypted id visible in an
        // assertion instead of two indistinguishable Guids.
        IdEncryption.Encrypt(Arg.Any<Guid>()).Returns(c => "enc:" + c.Arg<Guid>());
        IdEncryption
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

        Localizer[Arg.Any<string>()]
            .Returns(c =>
            {
                _localized.Add((c.Arg<string>(), null));
                return c.Arg<string>();
            });
        Localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns(c =>
            {
                _localized.Add((c.ArgAt<string>(0), c.ArgAt<object>(1)));
                return c.ArgAt<string>(0);
            });
    }

    internal EntityReferenceValueTypeHandler Create(MediaReferenceHandlerKind kind) =>
        kind switch
        {
            MediaReferenceHandlerKind.File => new FileValueTypeHandler(
                Localizer,
                EntityTypes,
                IdEncryption,
                ReadAuthorizer,
                MediaFiles
            ),
            MediaReferenceHandlerKind.Image => new ImageValueTypeHandler(
                Localizer,
                EntityTypes,
                IdEncryption,
                ReadAuthorizer,
                MediaFiles
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

    internal CustomField Definition(MediaReferenceHandlerKind kind) =>
        new()
        {
            Key = "medical_certificate",
            ValueType =
                kind is MediaReferenceHandlerKind.File
                    ? CustomFieldValueType.File
                    : CustomFieldValueType.Image,
        };

    /// <summary>
    /// Runs the synchronous half for real and hands back its output, because that is the only input
    /// <see cref="IReferenceValidatingValueTypeHandler.ValidateReferenceAsync"/>'s contract admits —
    /// constructing an <see cref="EntityReferenceValue"/> by hand instead would skip the registry
    /// resolution and the decryption, and would let a fence test pass against a target key the
    /// allowlist actually refuses.
    /// </summary>
    internal (EntityReferenceValueTypeHandler Handler, object? Validated) Validated(
        MediaReferenceHandlerKind kind,
        Guid mediaFileId
    )
    {
        var handler = Create(kind);
        var validated = handler.Validate(
            new EntityReferenceInput(MediaKey, "enc:" + mediaFileId),
            Definition(kind)
        );
        validated
            .IsSuccess.Should()
            .BeTrue("the fence can only be reached through a successful Validate");
        return (handler, validated.Value);
    }

    /// <summary>
    /// The file the port will report for <paramref name="mediaFileId"/>. Content type defaults to an
    /// image so that a fence-only case behaves identically for both handlers — Image's extra check
    /// then has nothing to say, which is what makes the two columns of a fence Theory comparable.
    /// </summary>
    internal void StoreFile(
        Guid mediaFileId,
        string? ownerEntityTypeKey,
        Guid? ownerEntityId,
        string contentType = "image/png"
    ) =>
        MediaFiles
            .GetAsync(mediaFileId, Arg.Any<CancellationToken>())
            .Returns(new MediaFileDescriptor(ownerEntityTypeKey, ownerEntityId, contentType));

    /// <summary>The port finds nothing — set explicitly rather than left to the substitute's default,
    /// so the case reads as a decision instead of an omission.</summary>
    internal void StoreNothing(Guid mediaFileId) =>
        MediaFiles
            .GetAsync(mediaFileId, Arg.Any<CancellationToken>())
            .Returns((MediaFileDescriptor?)null);

    /// <summary>
    /// Every value interpolated into the message for <paramref name="key"/> — the place a refusal
    /// leaks information from, since the message itself is only a resource key until a translation is
    /// applied to these.
    /// </summary>
    internal IReadOnlyList<string> LocalizedArgumentValues(string key) =>
        [
            .. _localized
                .Where(entry => entry.Key == key)
                .SelectMany(entry => ArgumentValues(entry.Args)),
        ];

    private static IEnumerable<string> ArgumentValues(object? args) =>
        args is null
            ? Enumerable.Empty<string>()
            : args.GetType()
                .GetProperties()
                .Select(property => property.GetValue(args)?.ToString() ?? string.Empty);
}
