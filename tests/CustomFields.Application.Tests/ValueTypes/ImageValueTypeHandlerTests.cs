using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.4. <see cref="ImageValueTypeHandler"/>'s own decisions: its enum member, its target
/// allowlist, its Descriptor's separate control key, and the content-type check that is the entire
/// behavioural difference between it and <see cref="FileValueTypeHandler"/>.
///
/// <para>
/// THE OWNER-PAIR FENCE IS NOT RE-COVERED HERE — it is shared production code, covered against BOTH
/// handlers in <see cref="MediaReferenceOwnerFenceTests"/>, which also defines the harness these tests
/// use. What IS covered here, and belongs nowhere else, is the ORDER: the fence runs first, so this
/// handler never reports what kind of file an id points at unless the caller already owns the file.
/// </para>
///
/// <para>
/// THE CONTENT-TYPE CHECK REFUSES WITH Validation, NOT Forbidden, and the contrast with the fence's
/// refusal beside it is the point rather than a detail. The caller may read the file and may attach it
/// to this record; it is simply the wrong KIND of file, which is a statement about the value's shape.
/// Reporting it as Forbidden would send someone to audit permissions for what is really "you picked a
/// PDF" — so every content-type case below asserts the error TYPE as well as the message.
/// </para>
///
/// <para>
/// WHAT THIS CHECK DOES NOT CLAIM, and the tests deliberately do not assert: nothing here proves the
/// stored bytes are a decodable image. The content type is the one recorded at registration, not a
/// re-sniff, so this is a field-shape guard and an image-only field must not be treated as safe to
/// render as trusted content. Validating uploaded bytes is the upload path's job, upstream of any
/// reference to them.
/// </para>
/// </summary>
public sealed class ImageValueTypeHandlerTests
{
    private readonly MediaReferenceHarness _h = new();

    private ImageValueTypeHandler Handler() =>
        new(_h.Localizer, _h.EntityTypes, _h.IdEncryption, _h.ReadAuthorizer, _h.MediaFiles);

    // ── The code-owned decisions ──────────────────────────────────────────────────────────────

    [Fact]
    public void Type_ShouldBeImage()
    {
        // Pinned for the same reason File's is: the stored integer is the only durable record of what a
        // value meant when it was written. It is asserted NOT to be File as well, because these two
        // types are near-identical siblings and a copy-paste that left the wrong member would produce
        // rows that claim to hold arbitrary files in a field the admin declared image-only.
        Handler().Type.Should().Be(CustomFieldValueType.Image);
        Handler().Type.Should().NotBe(CustomFieldValueType.File);
    }

    [Fact]
    public void AllowedTargetKeys_ShouldBeExactlyMediaFile()
    {
        // The same single key File pins, declared independently on this class rather than read from
        // that one -- either type could later be narrowed or widened without the other following. So it
        // is pinned independently too: a widening here is a new claim about another entity type's
        // tenant scoping, and media.file itself only qualifies because the owner-pair fence supplies
        // the scoping its nullable TenantId does not.
        ImageValueTypeHandler.AllowedTargetKeys.Should().BeEquivalentTo(["media.file"]);
    }

    [Theory]
    [InlineData(MediaReferenceHarness.StaffKey)]
    [InlineData(MediaReferenceHarness.UserKey)]
    public void Validate_ShouldRefuseARegisteredTargetThatIsNotAMediaFile(
        string registeredNonMediaKey
    )
    {
        // The allowlist WIRED rather than merely declared -- a handler that had inherited the base
        // class's permissive "any registered type" hook would accept both of these keys while the
        // assertion above still passed.
        var result = Handler()
            .Validate(
                new EntityReferenceInput(registeredNonMediaKey, "enc:" + Guid.NewGuid()),
                _h.Definition(MediaReferenceHandlerKind.Image)
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        result.Error.Message.Should().Be("customFields.values.referenceTargetTypeNotAllowed");
    }

    [Fact]
    public void ResolveTargetEntityTypeKey_ShouldAnswerMediaFile_EvenForAnUnpinnedDefinition()
    {
        // Derived from the one-key allowlist and guarded on Count == 1, so widening that list turns
        // this answer to null -- which pins the allowlist from a second angle and breaks every unpinned
        // Image field's picker if anyone does.
        Handler().ResolveTargetEntityTypeKey(null).Should().Be("media.file");
    }

    // ── Descriptor ────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Descriptor_ShouldNameItsOwnControl_DistinctFromFilesAndFromTheWrongShapedExistingOne()
    {
        var image = Handler().Descriptor;

        image.LabelKey.Should().Be("customField.valueTypes.image");
        image.FieldConfigType.Should().Be("media-image");
        image.HasOptions.Should().BeFalse();
        image.HasPlaceholder.Should().BeFalse();

        // NOT the frontend union's existing "image" member, which is drawn by the core form through an
        // image uploader whose value is a base64 string -- a control that produces a value the write
        // gate cannot accept at all, since this type stores a reference to a media row.
        image.FieldConfigType.Should().NotBe("image");

        // AND NOT File's key. Both types pin the same single target key, so nothing else carries the
        // image-only restriction: sharing one control key would leave the picker unable to tell an
        // Image field from a File field, and it would offer files this handler then refuses. Two keys
        // may still route to one component with a differing prop -- which is what "select" and
        // "multi-select" already do over one component.
        var file = new FileValueTypeHandler(
            _h.Localizer,
            _h.EntityTypes,
            _h.IdEncryption,
            _h.ReadAuthorizer,
            _h.MediaFiles
        ).Descriptor;
        image.FieldConfigType.Should().NotBe(file.FieldConfigType);
        image.LabelKey.Should().NotBe(file.LabelKey);
    }

    // ── The content-type check ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("image/png")]
    [InlineData("image/jpeg")]
    [InlineData("image/svg+xml")]
    [InlineData("IMAGE/PNG")]
    [InlineData("Image/Avif")]
    public async Task ValidateReferenceAsync_ShouldAcceptAnyImageContentType_CaseInsensitively(
        string contentType
    )
    {
        // A PREFIX test on the registered MIME type, not a closed list of subtypes: an allowlist of png
        // and jpeg would have to be extended for every format the upload path already accepts, and each
        // omission would look exactly like this field rejecting a valid photo. "IMAGE/PNG" and
        // "Image/Avif" are the case-insensitivity cases -- an Ordinal comparison would refuse a
        // perfectly good photo on the strength of how some upload client capitalized a header.
        var fileId = Guid.NewGuid();
        _h.StoreFile(
            fileId,
            MediaReferenceHarness.StaffKey,
            MediaReferenceHarness.RecordId,
            contentType
        );
        var handler = Handler();
        var definition = _h.Definition(MediaReferenceHandlerKind.Image);

        var validated = handler.Validate(
            new EntityReferenceInput("media.file", "enc:" + fileId),
            definition
        );
        var result = await handler.ValidateReferenceAsync(
            validated.Value,
            definition,
            _h.Owner,
            default
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(validated.Value);
    }

    [Fact]
    public async Task ValidateReferenceAsync_ShouldRefuseANonImage_WhileFileAcceptsTheIdenticalFile()
    {
        // THE PAIRED ASSERTION, and the reason it is one test over one stored row rather than two. A
        // refusal test alone cannot tell a working image check from a handler that refuses everything,
        // and an acceptance test alone cannot tell an image check from no check. Driving BOTH handlers
        // against the SAME owned PDF proves the difference is the content type and nothing else -- same
        // registry, same owner, same read authorizer, same row.
        var fileId = Guid.NewGuid();
        _h.StoreFile(
            fileId,
            MediaReferenceHarness.StaffKey,
            MediaReferenceHarness.RecordId,
            "application/pdf"
        );

        var image = Handler();
        var imageDefinition = _h.Definition(MediaReferenceHandlerKind.Image);
        var imageValidated = image.Validate(
            new EntityReferenceInput("media.file", "enc:" + fileId),
            imageDefinition
        );
        var refused = await image.ValidateReferenceAsync(
            imageValidated.Value,
            imageDefinition,
            _h.Owner,
            default
        );

        refused.IsFailure.Should().BeTrue();
        refused.Error.Message.Should().Be("customFields.values.mediaReferenceNotAnImage");
        // Validation, not Forbidden: the caller may read this file and may attach it here -- it is the
        // wrong KIND of file, which is a shape complaint. Forbidden would send someone to audit
        // permissions for "you picked a PDF", and it is the fence's answer, not this check's.
        refused.Error.Type.Should().Be(ErrorType.Validation);
        refused.Error.Message.Should().NotBe("customFields.values.mediaReferenceOwnerMismatch");

        var file = new FileValueTypeHandler(
            _h.Localizer,
            _h.EntityTypes,
            _h.IdEncryption,
            _h.ReadAuthorizer,
            _h.MediaFiles
        );
        var fileDefinition = _h.Definition(MediaReferenceHandlerKind.File);
        var fileValidated = file.Validate(
            new EntityReferenceInput("media.file", "enc:" + fileId),
            fileDefinition
        );
        var accepted = await file.ValidateReferenceAsync(
            fileValidated.Value,
            fileDefinition,
            _h.Owner,
            default
        );

        accepted
            .IsSuccess.Should()
            .BeTrue("a File field accepts whatever the upload path accepted");
    }

    [Theory]
    [InlineData("text/image")]
    [InlineData("application/image+json")]
    [InlineData("not-image/png")]
    public async Task ValidateReferenceAsync_ShouldRefuseATypeThatMerelyCONTAINSImage(
        string contentType
    )
    {
        // A PREFIX, not a substring. "text/image" and "application/image+json" both contain the word
        // and are not images, so a Contains-based check would admit them -- and "not-image/png" is the
        // one that shows why that matters: a MIME type an attacker or a sloppy upload client controls
        // can be made to contain any word at all. Only the leading "image/" means the thing this field
        // requires.
        var fileId = Guid.NewGuid();
        _h.StoreFile(
            fileId,
            MediaReferenceHarness.StaffKey,
            MediaReferenceHarness.RecordId,
            contentType
        );
        var handler = Handler();
        var definition = _h.Definition(MediaReferenceHandlerKind.Image);

        var validated = handler.Validate(
            new EntityReferenceInput("media.file", "enc:" + fileId),
            definition
        );
        var result = await handler.ValidateReferenceAsync(
            validated.Value,
            definition,
            _h.Owner,
            default
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Message.Should().Be("customFields.values.mediaReferenceNotAnImage");
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ValidateReferenceAsync_ShouldRefuseAFileWithNoRecordedContentType(
        string contentType
    )
    {
        // Should not be reachable -- the column is non-nullable and registration records what it was
        // given -- but "no recorded type" is not evidence of an image, and this is the type whose whole
        // job is to require one. Same message as a wrong type, deliberately: to whoever has to fix it,
        // both mean "this file is not usable in an image field".
        var fileId = Guid.NewGuid();
        _h.StoreFile(
            fileId,
            MediaReferenceHarness.StaffKey,
            MediaReferenceHarness.RecordId,
            contentType
        );
        var handler = Handler();
        var definition = _h.Definition(MediaReferenceHandlerKind.Image);

        var validated = handler.Validate(
            new EntityReferenceInput("media.file", "enc:" + fileId),
            definition
        );
        var result = await handler.ValidateReferenceAsync(
            validated.Value,
            definition,
            _h.Owner,
            default
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Message.Should().Be("customFields.values.mediaReferenceNotAnImage");
    }

    // ── Ordering: the fence decides before the content type is ever looked at ─────────────────

    [Fact]
    public async Task ValidateReferenceAsync_ShouldRefuseOnOwnership_BeforeJudgingWhatKindOfFileItIs()
    {
        // ORDERING, and it is a disclosure property rather than tidiness. The file below is owned by
        // somebody else AND is not an image, so both checks would refuse it -- but only the ownership
        // refusal may be reported. If the content-type check ran first, this handler would answer
        // "that is not an image" for an arbitrary guessed id, which tells a caller both that the id
        // resolves to a file and something about what that file is. Reversed, it is an oracle over
        // other tenants' media; in this order it says only "not yours".
        var fileId = Guid.NewGuid();
        _h.StoreFile(fileId, MediaReferenceHarness.UserKey, Guid.NewGuid(), "application/pdf");
        var handler = Handler();
        var definition = _h.Definition(MediaReferenceHandlerKind.Image);

        var validated = handler.Validate(
            new EntityReferenceInput("media.file", "enc:" + fileId),
            definition
        );
        var result = await handler.ValidateReferenceAsync(
            validated.Value,
            definition,
            _h.Owner,
            default
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Message.Should().Be("customFields.values.mediaReferenceOwnerMismatch");
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        // The assertion that makes this an ordering test rather than a second ownership test.
        result.Error.Message.Should().NotBe("customFields.values.mediaReferenceNotAnImage");
    }

    [Fact]
    public async Task ValidateReferenceAsync_ShouldRefuseOnTheReadGate_BeforeJudgingWhatKindOfFileItIs()
    {
        // The same property one layer out: a caller without medias.view is told only that the target is
        // not readable, never what kind of file it is, and the media port is not consulted at all -- so
        // no amount of guessing ids reveals which of them are images.
        var fileId = Guid.NewGuid();
        _h.StoreFile(
            fileId,
            MediaReferenceHarness.StaffKey,
            MediaReferenceHarness.RecordId,
            "application/pdf"
        );
        _h.ReadAuthorizer.CanReadAsync(
                MediaReferenceHarness.MediaKey,
                fileId,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        var handler = Handler();
        var definition = _h.Definition(MediaReferenceHandlerKind.Image);

        var validated = handler.Validate(
            new EntityReferenceInput("media.file", "enc:" + fileId),
            definition
        );
        var result = await handler.ValidateReferenceAsync(
            validated.Value,
            definition,
            _h.Owner,
            default
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Message.Should().Be("customFields.values.referenceTargetNotReadable");
        await _h.MediaFiles.DidNotReceiveWithAnyArgs().GetAsync(Guid.Empty, default);
    }
}
