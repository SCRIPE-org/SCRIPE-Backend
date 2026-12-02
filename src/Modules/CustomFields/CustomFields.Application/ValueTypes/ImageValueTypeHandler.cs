using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.4. A custom field holding one image — "player photo", "facility hero shot", "team crest".
/// <see cref="FileValueTypeHandler"/>'s sibling in every respect but one: it additionally requires
/// the referenced media file's stored content type to be an image. Same base class, same single-key
/// <c>media.file</c> allowlist, same owner-pair fence, no new column, no migration.
///
/// <para>
/// THE SAME OWNER-PAIR FENCE, FOR THE SAME REASON, AND IT IS STILL THE SECURITY-LOAD-BEARING PART.
/// <c>MediaFile.TenantId</c> is nullable and the ambient tenant filter is
/// <c>TenantId == null || TenantId == CurrentTenantId</c>, so a tenant-global media row is visible to
/// every tenant and <see cref="IEntityReadAuthorizer.CanReadAsync"/> — which resolves through
/// <see cref="IEntityExistenceRegistry"/> with <c>tenantId: null</c> — does not fence a media value
/// to the caller's tenant. Requiring the file's owner pair to be the record being edited does. The
/// full argument, including why that is strictly stronger than comparing tenant ids, is in
/// <see cref="FileValueTypeHandler"/>'s doc comment and is not restated here; the fence itself is
/// shared code (<see cref="MediaReferenceOwnership"/>) rather than a second copy.
/// </para>
///
/// <para>
/// THE CONTENT-TYPE CHECK IS THE WHOLE DIFFERENCE, AND IT IS WHY IMAGE IS ITS OWN ENUM MEMBER RATHER
/// THAN A CONFIGURED FILE FIELD. Both types pin the same single target key, so at write time nothing
/// else could distinguish them: there is no second piece of the value, and no definition-level
/// column, that a shared member could carry the restriction on. (Modelling it as a per-definition
/// setting would also put a content-type policy in data an admin types, which is the same objection
/// <see cref="UserReferenceValueTypeHandler"/> raises against pinning-by-configuration for its own
/// allowlist.) A distinct member additionally makes the stored integer say what the value MEANT when
/// it was written — "this field holds an image" — independently of any definition that may since have
/// been re-pointed.
/// </para>
///
/// <para>
/// IT REFUSES WITH VALIDATION, NOT FORBIDDEN, and the contrast with the owner-pair refusal beside it
/// is the point. The caller may read this file perfectly well and may attach it to this record; it is
/// simply the wrong KIND of file for this field, which is a statement about the value's shape and
/// nothing about authority. Reporting it as Forbidden would send someone to look at permissions for
/// what is really "you picked a PDF".
/// </para>
///
/// <para>
/// THE CONTENT TYPE IS THE ONE RECORDED AT REGISTRATION, not a re-sniff of the bytes —
/// <see cref="MediaFileDescriptor"/> says so explicitly. That is a real limit worth naming: this
/// check is a field-shape guard, not an assertion that the stored bytes are a decodable image, and
/// nothing here should be read as making an image-only field safe to render as trusted content.
/// Whatever validates uploaded bytes is the upload path's job, upstream of any reference to them.
/// </para>
/// </summary>
public sealed class ImageValueTypeHandler : EntityReferenceValueTypeHandler
{
    /// <summary>
    /// The code-owned target allowlist — the same single Media key
    /// <see cref="FileValueTypeHandler.AllowedTargetKeys"/> holds. Declared here rather than shared
    /// with that class because it is that class's own code-owned policy, not a constant the two
    /// happen to agree on: either type could later be narrowed or widened without the other
    /// following, and reading one handler's allowlist out of another would hide that. Ordinal
    /// comparison, against the registry's resolved canonical key and never against user input.
    /// </summary>
    public static readonly IReadOnlyList<string> AllowedTargetKeys = ["media.file"];

    /// <summary>
    /// The content-type prefix an image must carry. A prefix test on the registered MIME type, not a
    /// closed list of subtypes: an allowlist of <c>image/png</c>, <c>image/jpeg</c> and friends would
    /// have to be extended for every format the upload path already accepts (avif, heic, whatever
    /// comes next), and each omission would look exactly like this field rejecting a valid photo. The
    /// direction of that failure is also benign here, unlike in the security checks around it — the
    /// worst outcome of an over-broad prefix is a file that is not the kind of image someone expected,
    /// which the upload path is what constrains.
    /// </summary>
    private const string ImageContentTypePrefix = "image/";

    private readonly ILocalizer _l;
    private readonly IMediaFileOwnershipReader _mediaFiles;

    public ImageValueTypeHandler(
        ILocalizer localizer,
        IEntityTypeRegistry entityTypes,
        IIdEncryptionService idEncryption,
        IEntityReadAuthorizer readAuthorizer,
        IMediaFileOwnershipReader mediaFiles
    )
        : base(localizer, entityTypes, idEncryption, readAuthorizer)
    {
        _l = localizer;
        _mediaFiles = mediaFiles;
    }

    public override CustomFieldValueType Type => CustomFieldValueType.Image;

    /// <summary>
    /// FieldConfigType "media-image" — a NEW member of SCRIPE-Frontend's <c>FieldConfig["type"]</c>
    /// union, and deliberately not that union's existing <c>"image"</c> member, which is drawn by
    /// GenericForm's own switch through an image uploader whose value is a base64 STRING rather than a
    /// reference to a media row. Pointing at it would render a control producing the wrong value
    /// shape, the same trap <see cref="FileValueTypeHandler"/>'s Descriptor documents for
    /// <c>"file"</c>.
    ///
    /// <para>
    /// A SEPARATE KEY FROM FILE'S, rather than one shared media key, and the precedent is
    /// Select/MultiSelect rather than EntityReference/UserReference. Those two reference types can
    /// share <c>"server-select"</c> because what differs between them arrives on another property the
    /// control already reads. Nothing carries the image-only restriction: both types pin the same
    /// target key, so a shared FieldConfigType would leave the control unable to tell an Image field
    /// from a File field at all, and the picker would offer files the write gate then refuses. Two
    /// keys can still route to one component with a differing prop, which is precisely what
    /// <c>"select"</c> and <c>"multi-select"</c> do over one <c>GenericSelect</c>.
    /// </para>
    ///
    /// <para>
    /// HasPlaceholder false and HasOptions false, for the reasons
    /// <see cref="FileValueTypeHandler.Descriptor"/> gives; BadgeVariant "default", the shared
    /// reference/picker family tone.
    /// </para>
    /// </summary>
    public override ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.image",
            BadgeVariant: "default",
            HasPlaceholder: false,
            HasOptions: false,
            FieldConfigType: "media-image"
        );

    /// <inheritdoc />
    protected override bool IsAllowedTargetType(EntityTypeItem entityType) =>
        AllowedTargetKeys.Contains(entityType.Key, StringComparer.Ordinal);

    /// <inheritdoc />
    protected override string AllowedTargetTypeDescription => string.Join(", ", AllowedTargetKeys);

    /// <summary>
    /// Derived from <see cref="AllowedTargetKeys"/> rather than restating <c>media.file</c>, so the
    /// two can never disagree — see <see cref="FileValueTypeHandler.ImplicitTargetEntityTypeKey"/>.
    /// </summary>
    protected override string? ImplicitTargetEntityTypeKey =>
        AllowedTargetKeys.Count == 1 ? AllowedTargetKeys[0] : null;

    /// <summary>
    /// Runs the inherited read gate, then the shared owner-pair fence, then the image-only check — in
    /// that order, cheapest and most fundamental first. The ordering matters beyond tidiness: the
    /// content type is only read from a descriptor the fence has already accepted, so this method
    /// never reports what kind of file an id points at unless the caller was already entitled to know
    /// the file exists and belongs to the record they are editing. Reversed, it would answer
    /// "is this a JPEG" for arbitrary guessed ids.
    /// </summary>
    public override async Task<Result<object?>> ValidateReferenceAsync(
        object? validatedScalar,
        CustomField definition,
        ReferenceOwnerContext owner,
        CancellationToken ct
    )
    {
        var authorized = await base.ValidateReferenceAsync(validatedScalar, definition, owner, ct);
        if (authorized.IsFailure)
        {
            return authorized.Error;
        }

        if (authorized.Value is not EntityReferenceValue reference)
        {
            // Not reachable through the base, which returns its own input unchanged on success and
            // has already refused every other shape. Fails closed rather than letting an
            // unrecognized shape past the fence below.
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.referenceIncomplete", new { key = definition.Key }]
            );
        }

        var owned = await MediaReferenceOwnership.ResolveOwnedFileAsync(
            _mediaFiles,
            _l,
            reference,
            definition,
            owner,
            ct
        );
        if (owned.IsFailure)
        {
            return owned.Error;
        }

        // A blank content type fails with the same message as a wrong one. It should not be
        // reachable -- the column is non-nullable and registration records what it was given -- but
        // "no recorded type" is not evidence of an image, and this is the type whose whole job is to
        // require one.
        var contentType = owned.Value.ContentType;
        if (
            string.IsNullOrWhiteSpace(contentType)
            || !contentType.StartsWith(ImageContentTypePrefix, StringComparison.OrdinalIgnoreCase)
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.mediaReferenceNotAnImage", new { key = definition.Key }]
            );
        }

        return authorized;
    }
}
