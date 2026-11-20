using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 3.4. <see cref="FileValueTypeHandler"/>'s own decisions — the ones that are ITS and not the
/// shared fence's or the base reference type's:
///
/// <list type="number">
///   <item>the enum member it declares, pinned, because that integer is what a stored row says the
///         value MEANT and nothing else records it;</item>
///   <item>its target allowlist, pinned as a LIST — see below, this is the one that matters most;</item>
///   <item>that the allowlist is actually WIRED, at both the value-write and the
///         definition-configuration ends, rather than merely declared;</item>
///   <item>its Descriptor, including the two frontend control keys it must NOT be;</item>
///   <item>that it applies NO content-type restriction — the single behavioural difference from
///         <see cref="ImageValueTypeHandler"/>, and therefore the whole justification for two enum
///         members instead of one.</item>
/// </list>
///
/// <para>
/// THE OWNER-PAIR FENCE IS NOT COVERED HERE. It is shared production code and is covered against BOTH
/// handlers in <see cref="MediaReferenceOwnerFenceTests"/>, which is also where the harness these
/// tests use is defined and where the reasons for not inheriting
/// <see cref="EntityReferenceValueTypeHandlerTests"/> are set out. The only fence-adjacent case below
/// is the content-type one, and it needs an owned file simply to reach the point where a content type
/// could have been objected to.
/// </para>
///
/// <para>
/// WHY PINNING <see cref="FileValueTypeHandler.AllowedTargetKeys"/> AS A LIST IS THE MOST IMPORTANT
/// ASSERTION IN THIS FILE. <see cref="UserReferenceValueTypeHandler"/>'s doc comment argues at length
/// that a reference type's target allowlist is a SECURITY decision and therefore has to be owned by
/// code rather than by configuration an admin types — and that each key admitted to such a list is a
/// key whose tenant-scoping guarantees somebody checked. That argument is prose. A test that pins the
/// list is what makes it enforceable: adding a second key here is a one-line diff that looks like a
/// feature and is in fact a new claim about another entity type's tenancy, and it must not pass
/// unnoticed. <c>media.file</c> itself only qualifies BECAUSE of the owner-pair fence —
/// <c>MediaFile.TenantId</c> is nullable, so the ambient filter alone exposes tenant-global rows to
/// every tenant — so the allowlist and the fence are one decision, and widening either without the
/// other reopens the hole.
/// </para>
/// </summary>
public sealed class FileValueTypeHandlerTests
{
    private readonly MediaReferenceHarness _h = new();

    private FileValueTypeHandler Handler() =>
        new(_h.Localizer, _h.EntityTypes, _h.IdEncryption, _h.ReadAuthorizer, _h.MediaFiles);

    // ── The code-owned decisions ──────────────────────────────────────────────────────────────

    [Fact]
    public void Type_ShouldBeFile()
    {
        // Pinned because the stored integer is the ONLY durable record of what a value meant when it
        // was written -- a definition can be re-typed or re-pointed afterwards. A handler wired to the
        // wrong member would write rows that read back as some other kind of value forever.
        Handler().Type.Should().Be(CustomFieldValueType.File);
        Handler().Type.Should().NotBe(CustomFieldValueType.Image);
    }

    [Fact]
    public void AllowedTargetKeys_ShouldBeExactlyMediaFile()
    {
        // A LIST, not "contains media.file". See this file's header: every key on such a list is a
        // claim that somebody verified that entity type's tenant scoping, and media.file only qualifies
        // because the owner-pair fence supplies the scoping its nullable TenantId does not. A silent
        // widening to a second target is exactly the change this assertion exists to fail.
        FileValueTypeHandler.AllowedTargetKeys.Should().BeEquivalentTo(["media.file"]);
    }

    [Theory]
    [InlineData(MediaReferenceHarness.StaffKey)]
    [InlineData(MediaReferenceHarness.UserKey)]
    public void Validate_ShouldRefuseARegisteredTargetThatIsNotAMediaFile(
        string registeredNonMediaKey
    )
    {
        // The allowlist WIRED, not merely declared. Both keys here are registered, permitted, and
        // perfectly legal EntityReference targets -- one of them is UserReference's entire allowlist --
        // so a handler that had inherited the base class's permissive "any registered type" hook would
        // accept them and every assertion in this file except this one would still pass.
        var result = Handler()
            .Validate(
                new EntityReferenceInput(registeredNonMediaKey, "enc:" + Guid.NewGuid()),
                _h.Definition(MediaReferenceHandlerKind.File)
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        result.Error.Message.Should().Be("customFields.values.referenceTargetTypeNotAllowed");
    }

    [Fact]
    public void Validate_ShouldAcceptMediaFileAndStoreTheRegistrysCanonicalKey()
    {
        // The positive half of the same allowlist -- without it, a handler whose allowlist refused
        // EVERYTHING would satisfy the two refusal cases above. And the stored key is asserted to be
        // the registry's casing rather than the caller's, so two writes of the same file through
        // differently-cased keys land on the same row and the same index entry.
        var fileId = Guid.NewGuid();

        var result = Handler()
            .Validate(
                new EntityReferenceInput("MEDIA.FILE", "enc:" + fileId),
                _h.Definition(MediaReferenceHandlerKind.File)
            );

        result.IsSuccess.Should().BeTrue();
        var value = result.Value.Should().BeOfTypeAndWhich<EntityReferenceValue>().Subject;
        value.EntityTypeKey.Should().Be("media.file");
        value.EntityId.Should().Be(fileId);
    }

    [Fact]
    public void NormalizeTargetEntityTypeKey_ShouldApplyTheSameAllowlistAtConfigurationTime()
    {
        // The allowlist's OTHER end. An admin pinning a File definition goes through this method, and
        // if it did not enforce the same list, a definition could be pinned to a target every value
        // written against it would then be refused for -- a field that is impossible to fill in, with
        // the failure surfacing to an operator rather than to the admin who caused it.
        var handler = Handler();

        handler.NormalizeTargetEntityTypeKey("MEDIA.FILE").Value.Should().Be("media.file");

        var refused = handler.NormalizeTargetEntityTypeKey(MediaReferenceHarness.StaffKey);
        refused.IsFailure.Should().BeTrue();
        refused.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void ResolveTargetEntityTypeKey_ShouldAnswerMediaFile_EvenForAnUnpinnedDefinition()
    {
        // A File field needs no target configuration at all: its allowlist has exactly one member, so
        // the handler can tell a picker what to offer with nothing stored on the definition. This also
        // pins the allowlist from a second angle -- ImplicitTargetEntityTypeKey is DERIVED from the
        // list and guarded on Count == 1, so widening the list to two keys turns this answer to null
        // and breaks every unpinned File field's picker.
        Handler().ResolveTargetEntityTypeKey(null).Should().Be("media.file");
    }

    // ── Descriptor ────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Descriptor_ShouldNameANewMediaFileControl_AndNotEitherWrongShapedExistingOne()
    {
        var descriptor = Handler().Descriptor;

        descriptor.LabelKey.Should().Be("customField.valueTypes.file");
        descriptor.FieldConfigType.Should().Be("media-file");

        // THE TWO ASSERTIONS THAT CARRY THE DECISION, and both are about value SHAPE rather than
        // naming. "file" exists in the frontend's FieldConfig union and is drawn by the core form as a
        // native file input, whose value is a browser File object; "server-select" is what the two Wave
        // 4 reference types use, and its value is a plain selected id with no media semantics. Either
        // one would render a control that produces something the write gate cannot accept, so pointing
        // at them would look correct in a diff and ship a field nobody can fill in.
        descriptor.FieldConfigType.Should().NotBe("file");
        descriptor.FieldConfigType.Should().NotBe("server-select");
    }

    [Fact]
    public void Descriptor_ShouldClaimNeitherAPlaceholderNorAnOptionsList()
    {
        var descriptor = Handler().Descriptor;

        // HasOptions is load-bearing: SelectOptionsOwnership reads it to decide a type is
        // Select-shaped, and true would REQUIRE a definition-level Options string and route the value
        // through Select's option-id resolution. The target is a code-owned allowlist, which is not an
        // option list.
        descriptor.HasOptions.Should().BeFalse();

        // HasPlaceholder false is where this Descriptor departs from the reference family it inherits
        // from -- EntityReference and UserReference say true because their control genuinely is a
        // search box. A media control has no free-text input for a placeholder to prompt in, so true
        // would put a field in the admin catalog that nothing consumes.
        descriptor.HasPlaceholder.Should().BeFalse();
    }

    // ── The one behavioural difference from Image ─────────────────────────────────────────────

    [Theory]
    [InlineData("application/pdf")]
    [InlineData("application/octet-stream")]
    [InlineData("text/plain")]
    public async Task ValidateReferenceAsync_ShouldAcceptAnyContentType_WhenTheFileIsOwnedByTheRecord(
        string contentType
    )
    {
        // A File field accepts whatever the upload path accepted -- a signed waiver is a PDF, a scan is
        // whatever the scanner emitted. This is the ONLY behavioural difference between this handler
        // and ImageValueTypeHandler, and therefore the entire reason the wave added two enum members
        // rather than one: both pin the same single target key, so with no content-type rule there
        // would be nothing left at write time to tell them apart. The paired assertion -- Image
        // REFUSING the identical descriptor this accepts -- is in
        // ImageValueTypeHandlerTests.ValidateReferenceAsync_ShouldRefuseANonImage_WhileFileAcceptsTheIdenticalFile,
        // where the contrast can be made in one test against one stored row.
        var fileId = Guid.NewGuid();
        _h.StoreFile(
            fileId,
            MediaReferenceHarness.StaffKey,
            MediaReferenceHarness.RecordId,
            contentType
        );
        var handler = Handler();
        var definition = _h.Definition(MediaReferenceHandlerKind.File);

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
}
