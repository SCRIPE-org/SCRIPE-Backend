using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.4. A custom field holding one uploaded file — "signed waiver", "medical certificate",
/// "insurance document". Mechanically a reference, so it EXTENDS
/// <see cref="EntityReferenceValueTypeHandler"/> exactly as
/// <see cref="UserReferenceValueTypeHandler"/> does, pinning its target allowlist to the single
/// registered key <c>media.file</c>. Nothing about the five synchronous checks in
/// <see cref="EntityReferenceValueTypeHandler.Validate"/>, the id encryption, or the read gate is
/// re-implemented here; the one thing added is the owner-pair fence below.
///
/// <para>
/// NO NEW COLUMN AND NO MIGRATION. The stored value is Wave 4's existing target pair —
/// <c>ValueTargetEntityTypeKey</c> holding <c>media.file</c>, <c>ValueTargetEntityId</c> holding the
/// media file's own id — and <c>MediaFile</c> already carries the owner pair and content type the
/// fence reads, surfaced through <see cref="IMediaFileOwnershipReader"/>.
/// </para>
///
/// <para>
/// THE OWNER-PAIR FENCE IS WHAT MAKES <c>media.file</c> A LEGAL TARGET AT ALL, and it is the reason
/// this class overrides <see cref="ValidateReferenceAsync"/> instead of being a three-override
/// subclass like UserReference. <c>MediaFile.TenantId</c> IS NULLABLE, and
/// <c>BaseDbContext.ApplyTenantFilters</c> builds <c>TenantId == null || TenantId ==
/// CurrentTenantId</c> — so a tenant-global media row (a tenant branding logo, or anything uploaded
/// with no tenant context at all) is visible through the ambient filter to EVERY tenant.
/// <see cref="IEntityReadAuthorizer.CanReadAsync"/> resolves its target through
/// <see cref="IEntityExistenceRegistry"/> with <c>tenantId: null</c> and leans on that same ambient
/// filter, so the inherited read gate does NOT fence a media value to the caller's tenant. This is
/// the identical hazard that keeps <c>identity.admin</c> off
/// <see cref="UserReferenceValueTypeHandler"/>'s allowlist — read that comment; it names
/// <c>Admin.TenantId</c>'s nullability as the disqualifying property, and
/// <c>MediaFile.TenantId</c> has it too.
/// </para>
///
/// <para>
/// REQUIRING THE FILE'S OWNER PAIR TO BE THE RECORD BEING EDITED closes that, and closes it without
/// a tenant comparison anywhere in this class. A tenant-global file has a NULL owner pair, so it can
/// never match any record. A foreign tenant's file can only match if its owner pair names a record
/// in the caller's own tenant — and the save handler has already existence-checked that record
/// against <c>ICurrentUser.EffectiveTenantId</c> before this method runs. So the fence is strictly
/// stronger than comparing tenant ids would be, which is also why
/// <see cref="MediaFileDescriptor"/> deliberately carries no tenant id to compare against.
/// </para>
///
/// <para>
/// THE INHERITED READ GATE STILL RUNS AND STILL DOES REAL WORK. It holds the caller to the
/// <c>medias</c> resource's own view permission and proves the row resolves at all; it simply does
/// not answer the tenancy question, which is the one this override adds. Both run, base first, so
/// permission, allowlist, definition pin and decryption stay in exactly one place.
/// </para>
///
/// <para>
/// NO CONTENT-TYPE RESTRICTION HERE, deliberately: a File field accepts whatever the upload path
/// accepted. <see cref="ImageValueTypeHandler"/> is the type that narrows it, which is why the two
/// are separate enum members — both pin the same single target key, so nothing would be left to tell
/// one from the other at write time if they shared one.
/// </para>
///
/// <para>
/// KNOWN AND DELIBERATE AS OF THIS WAVE: no upload path populates
/// <c>MediaFile.OwnerEntityTypeKey</c>/<c>OwnerEntityId</c> yet. <c>MediaFileRegistration</c> accepts
/// an <c>Owner</c>, <c>MediaFileRegistrar</c> does not copy it onto the row, and no call site
/// supplies one — so every media row's owner pair is null and the fence below refuses every File and
/// Image value written today. That is the correct direction for a security fence to fail, and it is
/// not worked around here: the fix is an upload path that records the owner, never a weaker check.
/// </para>
/// </summary>
public sealed class FileValueTypeHandler : EntityReferenceValueTypeHandler
{
    /// <summary>
    /// The code-owned target allowlist — one key, the Media module's own registered entity type.
    /// Ordinal comparison, because it is compared against the registry's resolved canonical key and
    /// never against user input, the same contract
    /// <see cref="UserReferenceValueTypeHandler.AllowedTargetKeys"/> documents for its own single
    /// key.
    /// </summary>
    public static readonly IReadOnlyList<string> AllowedTargetKeys = ["media.file"];

    private readonly ILocalizer _l;
    private readonly IMediaFileOwnershipReader _mediaFiles;

    public FileValueTypeHandler(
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

    public override CustomFieldValueType Type => CustomFieldValueType.File;

    /// <summary>
    /// FieldConfigType "media-file" — a NEW member of SCRIPE-Frontend's <c>FieldConfig["type"]</c>
    /// union, unlike every Descriptor before it in this module, and deliberately not that union's
    /// existing <c>"file"</c> member. <c>"file"</c> is real but it is drawn by GenericForm's own
    /// switch as <c>&lt;Input type="file"&gt;</c>, whose value is a browser <c>File</c> object rather
    /// than a reference to a media row — so pointing at it would render a control that produces the
    /// wrong value shape entirely, which is the "declare a type nothing renders" trap wearing a
    /// disguise. A media reference must also be drawn by the CustomFields extension rather than by
    /// the core form, and <c>"file"</c> is not in the set that routes that way. Both facts verified
    /// against generic-form.tsx, not assumed.
    ///
    /// <para>
    /// HasPlaceholder: FALSE, the one place this Descriptor departs from the reference family it
    /// inherits from. EntityReference and UserReference declare true because their control genuinely
    /// is a search box, and a search box has a placeholder. A media reference has no free text to
    /// prompt for: whichever shape its control settles into — a picker over the record's own media,
    /// or an uploader that creates the file with the owner pair already set — nothing in it is a text
    /// input a placeholder could fill, so declaring true would put a field in the admin catalog that
    /// nothing consumes.
    /// </para>
    ///
    /// <para>
    /// HasOptions: false, for the base class's reason exactly — the target is a code-owned allowlist
    /// plus an optional definition pin, neither of which is an option list, and declaring true would
    /// route this type through <see cref="SelectOptionsOwnership"/> and Select's whole
    /// option-resolution path. BadgeVariant "default", shared with the rest of the reference/picker
    /// family; badge variants are not required to be unique.
    /// </para>
    /// </summary>
    public override ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.file",
            BadgeVariant: "default",
            HasPlaceholder: false,
            HasOptions: false,
            FieldConfigType: "media-file"
        );

    /// <inheritdoc />
    protected override bool IsAllowedTargetType(EntityTypeItem entityType) =>
        AllowedTargetKeys.Contains(entityType.Key, StringComparer.Ordinal);

    /// <inheritdoc />
    protected override string AllowedTargetTypeDescription => string.Join(", ", AllowedTargetKeys);

    /// <summary>
    /// Derived from <see cref="AllowedTargetKeys"/> rather than restating <c>media.file</c>, so the
    /// two can never disagree, and guarded on Count == 1 because with two allowed targets there is
    /// no single answer to give a picker and null becomes the honest response again — exactly the
    /// shape <see cref="UserReferenceValueTypeHandler"/> established.
    /// </summary>
    protected override string? ImplicitTargetEntityTypeKey =>
        AllowedTargetKeys.Count == 1 ? AllowedTargetKeys[0] : null;

    /// <summary>
    /// Adds the owner-pair fence on top of the inherited read gate — see this class's own doc
    /// comment for why that fence, and not <see cref="IEntityReadAuthorizer.CanReadAsync"/>, is what
    /// ties a media value to the caller's tenant.
    ///
    /// <para>
    /// <c>base</c> RUNS FIRST AND ITS FAILURE IS RETURNED UNCHANGED. That ordering is what keeps the
    /// read gate, the allowlist, the definition pin and the id decryption in exactly one place for
    /// every reference type; it also means an unauthorized caller never reaches the media read below,
    /// so this override cannot be turned into an existence oracle for files the caller may not see.
    /// </para>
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
            // unrecognized shape past the fence: an unfenced media reference is the one outcome this
            // class exists to prevent.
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

        return owned.IsFailure ? owned.Error : authorized;
    }
}

/// <summary>
/// Wave 3.4. The owner-pair fence both media reference types apply, written once.
///
/// <para>
/// IT LIVES BESIDE <see cref="FileValueTypeHandler"/> RATHER THAN ON A SHARED BASE CLASS because
/// File and Image are SIBLINGS — both sealed, neither derived from the other, since an Image is not
/// a kind of File and an intermediate class between them would exist only to hold this one method. A
/// protected hook on <see cref="EntityReferenceValueTypeHandler"/> was the other option and is
/// worse: it would put media vocabulary on the general reference type, which knows nothing about
/// media and must not start to. What is NOT acceptable is two copies — this is the check that fences
/// media values to the caller's tenant, and a duplicated security check is one that eventually gets
/// fixed in a single place. The module's naming precedent for a shared static rule of this shape is
/// <see cref="ValidatorKindOwnership"/> / <see cref="SelectOptionsOwnership"/> /
/// <see cref="ReferenceTargetOwnership"/>.
/// </para>
/// </summary>
internal static class MediaReferenceOwnership
{
    /// <summary>
    /// Resolves the referenced media file and refuses unless its owner pair IS the record being
    /// written. Returns the descriptor on success, so a caller that must constrain the file further
    /// (<see cref="ImageValueTypeHandler"/> and its content-type check) does not read the row twice.
    ///
    /// <para>
    /// A NULL DESCRIPTOR IS "NOT FOUND **OR** NOT VISIBLE TO THIS CALLER", indistinguishably — the
    /// port states that and requires its consumers to fail closed on it. So this refuses with a
    /// message that says no more than "not found", never retries with a wider query, and never
    /// reports which of the two it was.
    /// </para>
    ///
    /// <para>
    /// A NULL OR HALF-NULL OWNER PAIR FAILS. Library-style media — a folder asset, tenant branding —
    /// has no owning record, and "belongs to no record" must never be read as "belongs to this one":
    /// that is exactly the tenant-global row the fence exists to refuse. A half-null pair is not
    /// producible through <c>MediaFileOwner</c> at all, so it means out-of-band data, and treating it
    /// as unowned is the only safe reading.
    /// </para>
    ///
    /// <para>
    /// FORBIDDEN, NOT VALIDATION, for the mismatch: nothing about the submitted value is malformed —
    /// the caller is being told they may not attach this file to this record, which is a statement
    /// about authority. And the message NAMES NO OWNER. Reporting which record does own the file
    /// would answer a question the caller has no permission to ask, turning the refusal into the very
    /// cross-tenant disclosure the fence was added to prevent.
    /// </para>
    ///
    /// <para>
    /// OrdinalIgnoreCase on the key, matching <c>IEntityTypeRegistry</c>'s own comparer and the same
    /// leniency <see cref="EntityReferenceValueTypeHandler.Validate"/> applies to the definition pin.
    /// Both sides are normally canonical already — the owner key is resolved through the registry by
    /// the caller, and a media row's owner key is written from a registered key — so the leniency
    /// only bears on rows written before that normalization, where refusing over casing would be
    /// refusing over nothing. The id half is exact; there is no lenient form of a Guid.
    /// </para>
    /// </summary>
    internal static async Task<Result<MediaFileDescriptor>> ResolveOwnedFileAsync(
        IMediaFileOwnershipReader mediaFiles,
        ILocalizer l,
        EntityReferenceValue reference,
        CustomField definition,
        ReferenceOwnerContext owner,
        CancellationToken ct
    )
    {
        var descriptor = await mediaFiles.GetAsync(reference.EntityId, ct);
        if (descriptor is null)
        {
            return Error.Validation(
                ErrorCodes.NotFound,
                l["customFields.values.mediaReferenceNotFound", new { key = definition.Key }]
            );
        }

        var ownedByThisRecord =
            descriptor.OwnerEntityId is { } fileOwnerId
            && fileOwnerId == owner.EntityId
            && !string.IsNullOrWhiteSpace(descriptor.OwnerEntityTypeKey)
            && string.Equals(
                descriptor.OwnerEntityTypeKey,
                owner.EntityTypeKey,
                StringComparison.OrdinalIgnoreCase
            );

        if (!ownedByThisRecord)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                l["customFields.values.mediaReferenceOwnerMismatch", new { key = definition.Key }]
            );
        }

        return descriptor;
    }
}
