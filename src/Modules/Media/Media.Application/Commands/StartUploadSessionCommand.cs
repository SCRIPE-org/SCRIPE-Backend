using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Domain.Entities;

namespace Media.Application.Commands;

/// <summary>
/// Command to start a chunked file upload session.
/// </summary>
/// <param name="OwnerEntityTypeKey">
/// Optional owner pair (P-2), on the same terms as <c>UploadsController</c>'s
/// <c>/uploads/image</c> and <c>/uploads/video</c>: a key registered in
/// <see cref="IEntityTypeRegistry"/>, or null for a library-style asset with no
/// owning record. Both halves are required together — see
/// <see cref="StartUploadSessionCommandHandler"/>'s validation.
/// </param>
/// <param name="OwnerEntityId">The owning record's ENCRYPTED id, paired with <paramref name="OwnerEntityTypeKey"/>.</param>
public record StartUploadSessionCommand(
    Guid TenantId,
    string Name,
    string ContentType,
    long Size,
    int TotalChunks,
    Guid? FolderId,
    string? OwnerEntityTypeKey = null,
    string? OwnerEntityId = null
) : ICommand<StartUploadSessionResult>, IRequireFeature
{
    public string RequiredFeatureName => "Media.Enabled";
}

/// <summary>
/// Result of starting a chunked file upload session.
/// </summary>
public record StartUploadSessionResult(Guid SessionId);

/// <summary>
/// Handler for <see cref="StartUploadSessionCommand"/>.
/// </summary>
public sealed class StartUploadSessionCommandHandler(
    IFeatureChecker featureChecker,
    IMediaStorageUsageReader storageUsageReader,
    IRepository<MediaFolder, Guid> folderRepository,
    ICurrentUser currentUser,
    IEntityTypeRegistry entityTypes,
    IEntityExistenceRegistry existence,
    IIdEncryptionService idEncryption,
    ILocalizer l)
    : IRequestHandler<StartUploadSessionCommand, Result<StartUploadSessionResult>>
{
    private const long BytesPerMegabyte = 1024L * 1024L;

    public async Task<Result<StartUploadSessionResult>> Handle(
        StartUploadSessionCommand request,
        CancellationToken ct)
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Result.Failure<StartUploadSessionResult>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required."));
        }

        var validationError = Validate(request);
        if (validationError is not null)
        {
            return Result.Failure<StartUploadSessionResult>(validationError);
        }

        if (request.FolderId.HasValue)
        {
            var folderExists = await folderRepository.ExistsAsync(
                folder => folder.Id == request.FolderId.Value
                    && folder.TenantId == tenantId.Value
                    && !folder.IsDeleted,
                ct);

            if (!folderExists)
            {
                return Result.Failure<StartUploadSessionResult>(
                    Error.NotFound(ErrorCodes.NotFound, "The target media folder was not found."));
            }
        }

        // Resolved before the session directory/metadata are written to disk — same
        // reasoning as UploadsController.ResolveUploadOwnerAsync: a request naming a
        // record this caller may not attach files to must not leave a live session
        // behind for it to attach chunks to later.
        var ownerResult = await ResolveOwnerAsync(request, tenantId.Value, ct);
        if (ownerResult.Failure is not null)
        {
            return Result.Failure<StartUploadSessionResult>(ownerResult.Failure);
        }

        var maxFileSizeMb = await featureChecker.GetLimitAsync(
            tenantId.Value,
            "Media.MaxFileSizeMB",
            ct);

        if (maxFileSizeMb >= 0 && request.Size > maxFileSizeMb * BytesPerMegabyte)
        {
            return Result.Failure<StartUploadSessionResult>(
                Error.Validation(
                    ErrorCodes.FileTooLarge,
                    $"The file exceeds the edition limit of {maxFileSizeMb} MB."));
        }

        var maxStorageMb = await featureChecker.GetLimitAsync(
            tenantId.Value,
            "Media.MaxStorageMB",
            ct);

        if (maxStorageMb >= 0)
        {
            var usedBytes = await storageUsageReader.GetUsedStorageBytesAsync(tenantId.Value, ct);
            var maxStorageBytes = maxStorageMb * BytesPerMegabyte;

            if (usedBytes > maxStorageBytes - request.Size)
            {
                return Result.Failure<StartUploadSessionResult>(
                    Error.Validation(
                        ErrorCodes.QuotaExceeded,
                        $"The upload would exceed the edition storage limit of {maxStorageMb} MB."));
            }
        }

        var sessionId = Guid.NewGuid();
        var tempDir = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "temp",
            sessionId.ToString());

        try
        {
            Directory.CreateDirectory(tempDir);

            var metadata = new UploadSessionMetadata(
                tenantId.Value,
                request.Name,
                request.ContentType,
                request.Size,
                request.TotalChunks,
                request.FolderId,
                ownerResult.Owner?.EntityTypeKey,
                ownerResult.Owner?.EntityId);

            var metadataPath = Path.Combine(tempDir, "metadata.json");
            var json = JsonSerializer.Serialize(metadata);
            await File.WriteAllTextAsync(metadataPath, json, ct);

            return Result<StartUploadSessionResult>.Success(new StartUploadSessionResult(sessionId));
        }
        catch
        {
            TryDeleteDirectory(tempDir);
            return Result.Failure<StartUploadSessionResult>(
                Error.Problem(ErrorCodes.FileUploadFailed, "Unable to initialize the upload session."));
        }
    }

    /// <summary>
    /// Outcome of resolving the command's optional owner pair: either a validated owner (or a
    /// deliberate absence) or the error that refuses the session. Mirrors
    /// <c>UploadsController.ResolveUploadOwnerAsync</c>'s gate — same order, same reasoning,
    /// same reused localizer keys — because it answers the same question about the same kind
    /// of claim. See that method's remarks for why update permission (not mere existence) is
    /// required, and why the persisted key is the registry's canonical spelling.
    /// </summary>
    private readonly record struct ResolvedOwner(MediaFileOwner? Owner, Error? Failure);

    private async Task<ResolvedOwner> ResolveOwnerAsync(
        StartUploadSessionCommand request,
        Guid tenantId,
        CancellationToken ct)
    {
        var hasType = !string.IsNullOrWhiteSpace(request.OwnerEntityTypeKey);
        var hasId = !string.IsNullOrWhiteSpace(request.OwnerEntityId);

        // Neither half: a library-style session, exactly today's behaviour. No registry
        // lookup, no permission check, no existence query.
        if (!hasType && !hasId)
        {
            return new ResolvedOwner(null, null);
        }

        // Exactly one half — refused, never half-honoured. See
        // UploadsController.ResolveUploadOwnerAsync for why a half-supplied pair must not
        // fall back to "no owner": that silently produces the WEAKER, unowned state for a
        // caller who believes the session is attached to a record.
        if (hasType != hasId)
        {
            var missingField = hasType ? "ownerEntityId" : "ownerEntityTypeKey";
            return new ResolvedOwner(
                null,
                Error.Validation(ErrorCodes.Required, l["validation.required", new { field = missingField }]));
        }

        var entityType = entityTypes.Get(request.OwnerEntityTypeKey!);
        if (entityType is null)
        {
            return new ResolvedOwner(
                null,
                Error.Validation(
                    ErrorCodes.InvalidFormat,
                    l["customFields.unknownEntityType", new { key = request.OwnerEntityTypeKey! }]));
        }

        if (!currentUser.HasPermission($"{entityType.PermissionResource}.update"))
        {
            return new ResolvedOwner(null, Error.Forbidden(ErrorCodes.Forbidden, l["auth.forbidden"]));
        }

        var decrypted = idEncryption.TryDecrypt(request.OwnerEntityId!);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return new ResolvedOwner(
                null,
                Error.NotFound(ErrorCodes.InvalidId, l["customFields.values.invalidOwnerId"]));
        }

        var ownerId = decrypted.Value;
        if (!await existence.ExistsAsync(entityType.Key, ownerId, tenantId, ct))
        {
            var entityDisplayName = currentUser.Language == "ar" && !string.IsNullOrEmpty(entityType.DisplayNameAr)
                ? entityType.DisplayNameAr
                : entityType.DisplayNameEn;
            return new ResolvedOwner(
                null,
                Error.NotFound(
                    ErrorCodes.NotFound,
                    l["customFields.values.recordNotFound", new { entityType = entityDisplayName }]));
        }

        return new ResolvedOwner(new MediaFileOwner(entityType.Key, ownerId), null);
    }

    private static Error? Validate(StartUploadSessionCommand request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "The file name is required and must not exceed 200 characters.");
        }

        if (string.IsNullOrWhiteSpace(request.ContentType) || request.ContentType.Length > 100)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "The content type is required and must not exceed 100 characters.");
        }

        if (request.Size <= 0)
        {
            return Error.Validation(ErrorCodes.Range, "The declared file size must be greater than zero.");
        }

        if (request.TotalChunks <= 0 || request.TotalChunks > request.Size)
        {
            return Error.Validation(
                ErrorCodes.Range,
                "The total chunk count must be positive and cannot exceed the declared byte size.");
        }

        return null;
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup; a scheduled cleanup process can remove abandoned sessions.
        }
    }
}

/// <summary>
/// Metadata for an active upload session, persisted to disk (<c>metadata.json</c>) between
/// <see cref="StartUploadSessionCommand"/> and the <see cref="UploadChunkCommand"/> calls that
/// complete it.
/// </summary>
/// <param name="OwnerEntityTypeKey">
/// The owner pair (P-2), already validated and canonicalized by
/// <c>StartUploadSessionCommandHandler.ResolveOwnerAsync</c> at session start — null for
/// a library-style session. Carried on the row <see cref="UploadChunkCommandHandler"/> creates
/// when the session completes, so it must travel through this on-disk metadata rather than
/// being re-resolved (and re-authorized against a possibly-stale permission set) at completion
/// time.
/// </param>
/// <param name="OwnerEntityId">The owning record's DECRYPTED id, paired with <paramref name="OwnerEntityTypeKey"/>. Already validated; never re-decrypted.</param>
public record UploadSessionMetadata(
    Guid TenantId,
    string Name,
    string ContentType,
    long Size,
    int TotalChunks,
    Guid? FolderId,
    string? OwnerEntityTypeKey = null,
    Guid? OwnerEntityId = null
);
