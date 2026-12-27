using API.Extensions;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Media.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Consolidated file upload endpoints.
/// Supports both single-request image/video uploads (OperationalUserOnly)
/// and multi-part chunked file uploads (session-based).
///
/// <para>
/// THE IMAGE AND VIDEO ENDPOINTS ACCEPT AN OPTIONAL OWNER PAIR — the record the
/// uploaded file is attached to. Omitting it produces a library-style asset with
/// no owning record (tenant branding, folder assets), which is what every caller
/// did before the pair existed and is still the default. Supplying it writes
/// <c>MediaFile</c>'s owner columns, which two separate authorizers then read:
/// the File/Image custom-field value type refuses any media row whose owner pair
/// is not the record being edited, and <c>CanAccessFileQuery</c>'s owner-scoped
/// branch requires the caller to be authorized for the owning record. The
/// custom-field fence exists BECAUSE <c>MediaFile.TenantId</c> is nullable and
/// <c>BaseDbContext.ApplyTenantFilters</c> builds
/// <c>TenantId == null || TenantId == CurrentTenantId</c>, so tenant visibility
/// alone does not fence a media reference to one tenant. The owner pair is that
/// fence, and this is where it gets written.
/// </para>
///
/// <para>
/// SUPPLYING THE PAIR IS NECESSARY FOR A File/Image CUSTOM-FIELD VALUE BUT NOT
/// YET SUFFICIENT, and the missing half is not here. That value is a reference
/// envelope carrying the media row's ENCRYPTED id, and no endpoint returns one:
/// these two actions return only the URL (<see cref="MediaUploadResult"/>) because
/// <c>IMediaFileRegistrar.RegisterAsync</c> mints the row's id internally and
/// returns nothing, the <c>/medias</c> CRUD is over the separate <c>Medias</c>
/// entity rather than <c>MediaFile</c>, and <c>MediasController.UploadChunk</c>
/// returns a RAW <c>Guid</c> that <c>IIdEncryptionService.TryDecrypt</c> cannot
/// accept. Until some path hands back an encrypted <c>MediaFile</c> id, the owner
/// pair written here is consumed by the download authorization only.
/// </para>
///
/// <para>
/// The chunked <c>init</c>/<c>chunk</c> flow below deliberately carries no owner
/// pair: it runs on <see cref="IUploadService"/>, which writes to disk and
/// records nothing in the Media module — no <c>MediaFile</c> row is created
/// anywhere along it — so there is no row for an owner pair to live on. The
/// separate chunked flow that DOES create one — <c>MediasController.StartUploadSession</c>/
/// <c>UploadChunk</c> (Media's <c>StartUploadSessionCommand</c>/<c>UploadChunkCommand</c>) —
/// accepts the same optional owner pair on the same terms, validated by
/// <c>StartUploadSessionCommandHandler</c> at session start and carried through the
/// session's on-disk metadata to the row <c>UploadChunkCommandHandler</c> creates when
/// the last chunk lands.
/// </para>
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/uploads")]
[Authorize]
[BelongsToModule("Media")]
[EnableRateLimiting("per-user")]
public class UploadsController : ControllerBase
{
    private readonly IUploadService _uploadService;
    private readonly IFileService _fileService;
    private readonly IMediaFileRegistrar _mediaFileRegistrar;
    private readonly ICurrentUser _currentUser;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityExistenceRegistry _existence;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IMediaStorageUsageReader? _storageUsageReader;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    private static readonly HashSet<string> AllowedImageExtensions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ".png",
        ".jpg",
        ".jpeg",
        ".gif",
        ".svg",
        ".webp",
        ".ico",
    };

    private static readonly HashSet<string> AllowedVideoExtensions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ".mp4",
        ".webm",
        ".ogg",
        ".mov",
    };

    private const long MaxImageSize = 2 * 1024 * 1024; // 2 MB
    private const long MaxVideoSize = 50 * 1024 * 1024; // 50 MB

    public UploadsController(
        IUploadService uploadService,
        IFileService fileService,
        IMediaFileRegistrar mediaFileRegistrar,
        ICurrentUser currentUser,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry existence,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null,
        IMediaStorageUsageReader? storageUsageReader = null,
        IPermissionCatalogCache? permissionCatalog = null
    )
    {
        _uploadService = uploadService;
        _fileService = fileService;
        _mediaFileRegistrar = mediaFileRegistrar;
        _currentUser = currentUser;
        _entityTypes = entityTypes;
        _existence = existence;
        _idEncryption = idEncryption;
        _l = localizer;
        _featureChecker = featureChecker;
        _storageUsageReader = storageUsageReader;
        _permissionCatalog = permissionCatalog;
    }

    /// <summary>
    /// Upload an image for general use (logos, icons, branding).
    /// Max file size: 2 MB. Allowed types: PNG, JPG, JPEG, GIF, SVG, WebP, ICO.
    /// Returns the public URL that can be stored in entity fields.
    ///
    /// <para>
    /// Optionally attach the image to a record by sending both
    /// <c>ownerEntityTypeKey</c> and <c>ownerEntityId</c> form fields — see
    /// <see cref="MediaUploadOwnerForm"/> and <see cref="ResolveUploadOwnerAsync"/>.
    /// Sending neither is the pre-existing behaviour and is unchanged.
    /// </para>
    /// </summary>
    [HttpPost("image"), EnableRateLimiting("mutation-api")]
    [OperationalUserOnly]
    [PermissionRequired("medias.create")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(MediaUploadResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [RequestSizeLimit(MaxImageSize)]
    public async Task<IActionResult> UploadImage(
        IFormFile file,
        [FromForm] MediaUploadOwnerForm? owner,
        CancellationToken ct
    )
    {
        if (file == null || file.Length == 0)
            return this.BadRequestError("No file provided.");

        if (file.Length > MaxImageSize)
            return this.BadRequestError("File exceeds 2 MB limit.");

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedImageExtensions.Contains(ext))
            return this.BadRequestError(
                $"File type '{ext}' is not allowed. Allowed: {string.Join(", ", AllowedImageExtensions)}"
            );

        var quotaFailure = await CheckMediaFeatureAndQuotaAsync(file.Length, ct);
        if (quotaFailure is not null)
            return quotaFailure;

        // Resolved BEFORE a single byte is written. An owner pair naming a record
        // this caller may not write to must not leave a file on disk it can then
        // reference; and the request is going to fail either way, so failing it
        // before the storage write is the only version with no orphan to clean up.
        var resolvedOwner = await ResolveUploadOwnerAsync(owner, ct);
        if (resolvedOwner.Failure is not null)
            return resolvedOwner.Failure;

        using var stream = file.OpenReadStream();
        var uniqueFileName = _fileService.GenerateUniqueFileName(file.FileName);
        var url = await _fileService.SaveFileAsync(stream, file.FileName, "image", uniqueFileName);

        // Makes the upload discoverable via CanAccessFileQuery/DownloadsController.
        // No tenant context (a system/global user with no drill-down) means this
        // is genuinely tenant-global — e.g. a system-wide default logo — never a
        // guess at a specific tenant's ownership.
        //
        // A null TenantId TOGETHER WITH an owner pair is a legal and safe
        // combination, not a contradiction to be "fixed" later: a tenant-global row
        // is visible to every caller through the ambient filter, but
        // CanAccessFileQuery returns true immediately only for a row with NO owner
        // pair — with one, it additionally requires IEntityReadAuthorizer to
        // authorize the owning record, which resolves through that module's own
        // tenant-filtered context. Recording the owner therefore makes such a row
        // strictly more restricted than leaving it ownerless, never less.
        await _mediaFileRegistrar.RegisterAsync(
            new MediaFileRegistration(
                Name: Path.GetFileNameWithoutExtension(file.FileName),
                FileName: uniqueFileName,
                ContentType: file.ContentType,
                Size: file.Length,
                StoragePath: url,
                PublicUrl: url,
                TenantId: _currentUser.EffectiveTenantId,
                Owner: resolvedOwner.Owner
            ),
            ct
        );

        return Ok(new MediaUploadResult(url));
    }

    /// <summary>
    /// Upload a video for general use (builder backgrounds, hero videos).
    /// Max file size: 50 MB. Allowed types: MP4, WebM, OGG, MOV.
    /// Returns the relative URL that can be stored in entity fields.
    ///
    /// <para>
    /// Takes the same optional owner pair as <see cref="UploadImage"/>, on the
    /// same terms. It is offered here too because the owner pair is about which
    /// record a file belongs to, not about what kind of file it is — the P-2
    /// download authorization in <c>CanAccessFileQuery</c> reads it for every
    /// media row regardless of type. (A File custom field can hold a video; only
    /// the Image value type narrows by content type.)
    /// </para>
    /// </summary>
    [HttpPost("video"), EnableRateLimiting("mutation-api")]
    [OperationalUserOnly]
    [PermissionRequired("medias.create")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(MediaUploadResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [RequestSizeLimit(MaxVideoSize)]
    public async Task<IActionResult> UploadVideo(
        IFormFile file,
        [FromForm] MediaUploadOwnerForm? owner,
        CancellationToken ct
    )
    {
        if (file == null || file.Length == 0)
            return this.BadRequestError("No file provided.");

        if (file.Length > MaxVideoSize)
            return this.BadRequestError("File exceeds 50 MB limit.");

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedVideoExtensions.Contains(ext))
            return this.BadRequestError(
                $"File type '{ext}' is not allowed. Allowed: {string.Join(", ", AllowedVideoExtensions)}"
            );

        var quotaFailure = await CheckMediaFeatureAndQuotaAsync(file.Length, ct);
        if (quotaFailure is not null)
            return quotaFailure;

        // Before the storage write — see UploadImage.
        var resolvedOwner = await ResolveUploadOwnerAsync(owner, ct);
        if (resolvedOwner.Failure is not null)
            return resolvedOwner.Failure;

        using var stream = file.OpenReadStream();
        var uniqueFileName = _fileService.GenerateUniqueFileName(file.FileName);
        var url = await _fileService.SaveFileAsync(stream, file.FileName, "video", uniqueFileName);

        // See UploadImage — makes the upload discoverable via CanAccessFileQuery.
        await _mediaFileRegistrar.RegisterAsync(
            new MediaFileRegistration(
                Name: Path.GetFileNameWithoutExtension(file.FileName),
                FileName: uniqueFileName,
                ContentType: file.ContentType,
                Size: file.Length,
                StoragePath: url,
                PublicUrl: url,
                TenantId: _currentUser.EffectiveTenantId,
                Owner: resolvedOwner.Owner
            ),
            ct
        );

        return Ok(new MediaUploadResult(url));
    }

    /// <summary>
    /// Outcome of resolving the optional owner pair: either a validated owner (or
    /// a deliberate absence) or the response that refuses the request. Exactly one
    /// of the two is ever non-null, and a caller checks <see cref="Failure"/> first.
    /// </summary>
    private readonly record struct ResolvedUploadOwner(
        MediaFileOwner? Owner,
        IActionResult? Failure
    );

    /// <summary>
    /// Turns the two wire fields into ONE validated <see cref="MediaFileOwner"/>,
    /// or into the refusal that stops the upload. This is the only place in the
    /// upload path that ever sees the halves separately: everything downstream
    /// receives a <see cref="MediaFileOwner"/> or nothing, which is the property
    /// that type exists to guarantee and the reason <c>MediaFileRegistration</c>
    /// takes one optional owner instead of two optional strings.
    ///
    /// <para>
    /// THE GATE IS A MIRROR OF <c>SaveEntityCustomFieldValuesCommandHandler.Handle</c>'s
    /// — deliberately, and in the same order, because it is answering the same
    /// question about the same record: registered type, then update permission on
    /// that type's own permission resource, then decrypt, then tenant-scoped
    /// existence. Its error codes and localized messages are reused rather than
    /// restated so the two paths cannot drift into disagreeing about what a bad
    /// owner reference is. Permission is checked BEFORE decryption for the same
    /// reason it is there: an unauthorized caller learns nothing about whether the
    /// id they guessed was even well-formed.
    /// </para>
    ///
    /// <para>
    /// UPDATE PERMISSION, NOT MERE EXISTENCE, and that is a deliberate choice
    /// against the weaker option. Existence alone does prove tenancy, and the
    /// custom-field save path re-checks update permission before it will store a
    /// reference — so for THAT consumer, existence here would have been enough.
    /// But the owner pair has a second consumer with no such recheck:
    /// <c>CanAccessFileQuery</c>'s P-2 branch grants a download to anyone who can
    /// READ the owning record. Writing the pair therefore mints a claim that
    /// widens who may read the file, and a caller with read-only access to a record
    /// could otherwise plant content into that record's readable surface. Minting
    /// an authorization-bearing claim about a record should require write authority
    /// over it. The cost is nil for existing callers: an upload with no owner pair
    /// never reaches this check.
    /// </para>
    ///
    /// <para>
    /// THE PERSISTED KEY IS THE REGISTRY'S CANONICAL ONE, never the caller's
    /// spelling. <c>IEntityTypeRegistry</c> resolves case-insensitively, so
    /// <c>"Media.File"</c> and <c>"media.file"</c> both resolve — but the key is
    /// then handed to <c>IEntityExistenceRegistry</c>, whose per-module checkers
    /// switch on the exact key, and it is stored on the row for later comparison.
    /// Canonicalizing once here is what keeps those three uses agreeing.
    /// </para>
    /// </summary>
    private async Task<ResolvedUploadOwner> ResolveUploadOwnerAsync(
        MediaUploadOwnerForm? form,
        CancellationToken ct
    )
    {
        // No owner pair at all: a library-style asset. Every caller that existed
        // before the pair did lands here, and lands here with no extra query, no
        // extra permission requirement and no behavioural change of any kind.
        if (form is null || form.IsAbsent())
        {
            return new ResolvedUploadOwner(null, null);
        }

        // Exactly one half. Refused, never half-honoured: silently dropping the
        // supplied half would return 200 for an upload the caller believes is
        // attached to a record and which is in fact an unowned library asset —
        // and unowned is the weaker state, since CanAccessFileQuery treats a null
        // pair as "tenant filter alone decides". A malformed request shape, so a
        // plain 400 in this controller's own existing style, alongside "No file
        // provided" and "File exceeds 2 MB limit".
        if (form.IsHalfSupplied())
        {
            var missingField = string.IsNullOrWhiteSpace(form.OwnerEntityTypeKey)
                ? "ownerEntityTypeKey"
                : "ownerEntityId";
            return new ResolvedUploadOwner(
                null,
                this.BadRequestError(_l["validation.required", new { field = missingField }])
            );
        }

        var entityType = _entityTypes.Get(form.OwnerEntityTypeKey!);
        if (entityType is null)
        {
            return Refuse(
                Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["customFields.unknownEntityType", new { key = form.OwnerEntityTypeKey! }]
                )
            );
        }

        var ownerUpdatePermission = $"{entityType.PermissionResource}.update";
        if (
            _featureChecker is not null
            && _permissionCatalog is not null
            && _currentUser.EffectiveTenantId is { } effectiveTenantId
            && effectiveTenantId != Guid.Empty
            && !await _permissionCatalog.IsPermissionFeatureEnabledAsync(
                ownerUpdatePermission,
                _featureChecker,
                effectiveTenantId,
                ct
            )
        )
        {
            return Refuse(Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]));
        }

        if (!_currentUser.HasPermission(ownerUpdatePermission))
        {
            return Refuse(Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]));
        }

        var decrypted = _idEncryption.TryDecrypt(form.OwnerEntityId!);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Refuse(
                Error.NotFound(ErrorCodes.InvalidId, _l["customFields.values.invalidOwnerId"])
            );
        }

        var ownerId = decrypted.Value;
        if (
            !await _existence.ExistsAsync(
                entityType.Key,
                ownerId,
                _currentUser.EffectiveTenantId,
                ct
            )
        )
        {
            var entityDisplayName =
                _currentUser.Language == "ar" && !string.IsNullOrEmpty(entityType.DisplayNameAr)
                    ? entityType.DisplayNameAr
                    : entityType.DisplayNameEn;
            return Refuse(
                Error.NotFound(
                    ErrorCodes.NotFound,
                    _l["customFields.values.recordNotFound", new { entityType = entityDisplayName }]
                )
            );
        }

        return new ResolvedUploadOwner(new MediaFileOwner(entityType.Key, ownerId), null);

        ResolvedUploadOwner Refuse(Error error) => new(null, this.ErrorResult(error));
    }

    private async Task<IActionResult?> CheckMediaFeatureAndQuotaAsync(
        long fileSize,
        CancellationToken ct
    )
    {
        if (_featureChecker is null || !_currentUser.EffectiveTenantId.HasValue)
            return null;

        var tenantId = _currentUser.EffectiveTenantId.Value;
        if (!await _featureChecker.IsEnabledAsync(tenantId, "Media.Enabled", ct))
        {
            return this.ErrorResult(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Media module is not enabled for this tenant."
                )
            );
        }

        const long bytesPerMb = 1024L * 1024L;
        var maxFileSizeMb = await _featureChecker.GetLimitAsync(
            tenantId,
            "Media.MaxFileSizeMB",
            ct
        );
        if (maxFileSizeMb >= 0 && fileSize > maxFileSizeMb * bytesPerMb)
        {
            return this.ErrorResult(
                Error.Validation(
                    ErrorCodes.FileTooLarge,
                    $"The file exceeds the edition limit of {maxFileSizeMb} MB."
                )
            );
        }

        if (_storageUsageReader is not null)
        {
            var maxStorageMb = await _featureChecker.GetLimitAsync(
                tenantId,
                "Media.MaxStorageMB",
                ct
            );
            if (maxStorageMb >= 0)
            {
                var usedBytes = await _storageUsageReader.GetUsedStorageBytesAsync(tenantId, ct);
                if (usedBytes > maxStorageMb * bytesPerMb - fileSize)
                {
                    return this.ErrorResult(
                        Error.Validation(
                            ErrorCodes.QuotaExceeded,
                            $"The upload would exceed the edition storage limit of {maxStorageMb} MB."
                        )
                    );
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Initialize a new file upload session
    /// </summary>
    [HttpPost("init"), EnableRateLimiting("mutation-api")]
    [OperationalUserOnly]
    [PermissionRequired("medias.create")]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> InitializeUpload([FromBody] InitUploadRequest request)
    {
        var category = string.IsNullOrEmpty(request.Scheme) ? "document" : request.Scheme;

        try
        {
            var uploadId = await _uploadService.InitializeUploadAsync(
                request.FileName,
                request.FileSize,
                category
            );

            return Ok(new { uploadId });
        }
        catch (InvalidOperationException)
        {
            return this.BadRequestError("Invalid upload initialization request.");
        }
        catch (ArgumentException)
        {
            return this.BadRequestError("Invalid upload initialization request.");
        }
    }

    /// <summary>
    /// Upload a file chunk
    /// </summary>
    [HttpPost("{uploadId}/chunk"), EnableRateLimiting("mutation-api")]
    [OperationalUserOnly]
    [PermissionRequired("medias.create")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> UploadChunk(
        string uploadId,
        [FromForm] UploadChunkRequest request
    )
    {
        if (request.Chunk == null || request.Chunk.Length == 0)
            return this.BadRequestError("Invalid chunk");

        try
        {
            using var stream = request.Chunk.OpenReadStream();
            await _uploadService.UploadChunkAsync(uploadId, stream, request.Offset);
            return Ok();
        }
        catch (InvalidOperationException)
        {
            return this.BadRequestError("Invalid upload chunk request.");
        }
    }

    /// <summary>
    /// Get upload status
    /// </summary>
    [HttpGet("{uploadId}")]
    [OperationalUserOnly]
    [PermissionRequired("medias.create")]
    public async Task<IActionResult> GetStatus(string uploadId)
    {
        var status = await _uploadService.GetUploadStatusAsync(uploadId);
        if (status == null)
            return NotFound();

        return Ok(status);
    }
}

/// <summary>
/// The optional owner pair as it arrives on a <c>multipart/form-data</c> upload:
/// form fields <c>ownerEntityTypeKey</c> and <c>ownerEntityId</c>.
///
/// <para>
/// TWO NULLABLE STRINGS HERE, AND NOT A <c>MediaFileOwner</c>, because a multipart
/// body genuinely is two flat fields and no DTO can make the wire atomic. What this
/// type does instead is confine the half-populated state to exactly one place: it
/// exposes only <see cref="IsAbsent"/> and <see cref="IsHalfSupplied"/>, so the
/// single method that reads it (<c>UploadsController.ResolveUploadOwnerAsync</c>)
/// must decide between "no owner", "refuse" and "one validated
/// <c>MediaFileOwner</c>" before anything else can touch the halves. Nothing
/// downstream — not the registrar, not the row — ever receives one half.
/// </para>
///
/// <para>
/// INIT-ONLY PROPERTIES RATHER THAN A POSITIONAL RECORD, so MVC binds through the
/// parameterless constructor and per-property setters. A form that carries neither
/// field then yields an instance with two nulls, which <see cref="IsAbsent"/> reads
/// as the library-style upload it is, instead of depending on constructor-binding
/// behaviour for an entirely absent complex parameter.
/// </para>
///
/// <para>
/// THE TWO PREDICATES ARE METHODS, NOT PROPERTIES, and that is about the generated
/// API description rather than about style: OpenAPI schema generation enumerates a
/// form model's readable properties, so getter-only properties would surface in the
/// multipart schema as two extra fields a caller might think they are meant to send.
/// A method cannot appear there at all.
/// </para>
///
/// <para>
/// The id is ENCRYPTED, like every other id this API accepts from a client — it is
/// decrypted with <c>IIdEncryptionService.TryDecrypt</c> and refused on failure.
/// A raw Guid is not accepted here, and accepting one would be a hole: it would let
/// a caller name a record by its internal key.
/// </para>
/// </summary>
public sealed record MediaUploadOwnerForm
{
    /// <summary>A key registered in <c>IEntityTypeRegistry</c>, e.g. <c>hrms.staff-member</c>.</summary>
    public string? OwnerEntityTypeKey { get; init; }

    /// <summary>The owning record's ENCRYPTED id.</summary>
    public string? OwnerEntityId { get; init; }

    /// <summary>
    /// Neither half supplied — a library-style asset with no owning record, which
    /// is the default and the pre-existing behaviour. Whitespace counts as absent:
    /// an empty form field is what a client sends when it means "no owner", and
    /// treating <c>""</c> as supplied would turn that into a half-supplied 400.
    /// </summary>
    public bool IsAbsent() =>
        string.IsNullOrWhiteSpace(OwnerEntityTypeKey) && string.IsNullOrWhiteSpace(OwnerEntityId);

    /// <summary>
    /// Exactly one half supplied. Always a client error — see
    /// <c>UploadsController.ResolveUploadOwnerAsync</c> for why it is refused
    /// rather than treated as either of the two complete states.
    /// </summary>
    public bool IsHalfSupplied() =>
        string.IsNullOrWhiteSpace(OwnerEntityTypeKey) != string.IsNullOrWhiteSpace(OwnerEntityId);
}

/// <summary>
/// Represents the InitUploadRequest type.
/// </summary>
public record InitUploadRequest(string FileName, long FileSize, string? Scheme = "document");

/// <summary>
/// Represents the UploadChunkRequest type.
/// </summary>
public record UploadChunkRequest(IFormFile Chunk, long Offset);

/// <summary>
/// Result returned after a successful media upload (image or video).
/// </summary>
public sealed record MediaUploadResult(string Url);
