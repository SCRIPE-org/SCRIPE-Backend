using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Domain.Entities;

namespace Media.Application.Commands;

/// <summary>
/// Command to initialize a chunked file upload session for media assets.
/// </summary>
/// <param name="TenantId">The unique identifier of the owning tenant.</param>
/// <param name="Name">The original filename of the asset being uploaded.</param>
/// <param name="ContentType">The MIME content type of the file payload.</param>
/// <param name="Size">The total declared size of the file in bytes.</param>
/// <param name="TotalChunks">The total count of sequential chunks required to complete the upload.</param>
/// <param name="FolderId">The optional destination media folder identifier within the tenant scope.</param>
/// <param name="OwnerEntityTypeKey">
/// An optional entity type classification key registered in <see cref="IEntityTypeRegistry"/>,
/// paired with <paramref name="OwnerEntityId"/> to bind the asset directly to an owning record.
/// </param>
/// <param name="OwnerEntityId">The encrypted entity identifier of the owning domain record.</param>
/// <summary>
/// Represents the StartUploadSessionCommand type.
/// </summary>
public record StartUploadSessionCommand(
    Guid TenantId,
    string Name,
    string ContentType,
    long Size,
    int TotalChunks,
    Guid? FolderId,
    string? OwnerEntityTypeKey = null,
    string? OwnerEntityId = null
) : ICommand<StartUploadSessionResult>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Gets the name of the feature entitlement required to initiate media uploads.
    /// </summary>
    public string RequiredFeatureName => "Media.Enabled";
}

/// <summary>
/// Result returned upon successful creation and initialization of a chunked upload session.
/// </summary>
/// <param name="SessionId">The unique identifier assigned to the new upload session.</param>
/// <summary>
/// Represents the StartUploadSessionResult type.
/// </summary>
public record StartUploadSessionResult(Guid SessionId);

/// <summary>
/// Coordinates validation, quota checks, ownership verification, and disk initialization
/// for incoming chunked media upload requests.
/// </summary>
public sealed partial class StartUploadSessionCommandHandler(
    IFeatureChecker featureChecker,
    IMediaStorageUsageReader storageUsageReader,
    IRepository<MediaFolder, Guid> folderRepository,
    ICurrentUser currentUser,
    IEntityTypeRegistry entityTypes,
    IEntityExistenceRegistry existence,
    IIdEncryptionService idEncryption,
    ILocalizer l,
    IPermissionCatalogCache? permissionCatalog = null
) : IRequestHandler<StartUploadSessionCommand, Result<StartUploadSessionResult>>
{
    private const long BytesPerMegabyte = 1024L * 1024L;
    private const int MaxAllowedChunks = 1000;

    private static readonly HashSet<string> AllowedExtensions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".gif",
        ".webp",
        ".svg",
        ".ico",
        ".mp4",
        ".webm",
        ".mov",
        ".ogg",
        ".pdf",
        ".doc",
        ".docx",
        ".xls",
        ".xlsx",
        ".pptx",
    };

    /// <summary>
    /// Handles the chunked upload session initiation by validating inputs, verifying quota limits,
    /// authorizing optional entity ownership, and preparing the on-disk temporary staging directory.
    /// </summary>
    /// <param name="request">The start upload session command.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A result containing the created session identifier, or a validation/authorization failure.</returns>
    public async Task<Result<StartUploadSessionResult>> Handle(
        StartUploadSessionCommand request,
        CancellationToken ct
    )
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Result.Failure<StartUploadSessionResult>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.")
            );
        }

        var validationError = Validate(request);
        if (validationError is not null)
        {
            return Result.Failure<StartUploadSessionResult>(validationError);
        }

        if (request.FolderId.HasValue)
        {
            var folderExists = await folderRepository.ExistsAsync(
                folder =>
                    folder.Id == request.FolderId.Value
                    && folder.TenantId == tenantId.Value
                    && !folder.IsDeleted,
                ct
            );

            if (!folderExists)
            {
                return Result.Failure<StartUploadSessionResult>(
                    Error.NotFound(ErrorCodes.NotFound, "The target media folder was not found.")
                );
            }
        }

        // Validate and authorize any declared owner entity before creating the session directory
        // on disk to prevent unauthorized callers from creating orphaned staging sessions.
        var ownerResult = await ResolveOwnerAsync(request, tenantId.Value, ct);
        if (ownerResult.Failure is not null)
        {
            return Result.Failure<StartUploadSessionResult>(ownerResult.Failure);
        }

        var maxFileSizeMb = await featureChecker.GetLimitAsync(
            tenantId.Value,
            "Media.MaxFileSizeMB",
            ct
        );

        if (maxFileSizeMb >= 0 && request.Size > maxFileSizeMb * BytesPerMegabyte)
        {
            return Result.Failure<StartUploadSessionResult>(
                Error.Validation(
                    ErrorCodes.FileTooLarge,
                    $"The file exceeds the edition limit of {maxFileSizeMb} MB."
                )
            );
        }

        var maxStorageMb = await featureChecker.GetLimitAsync(
            tenantId.Value,
            "Media.MaxStorageMB",
            ct
        );

        if (maxStorageMb >= 0)
        {
            var usedBytes = await storageUsageReader.GetUsedStorageBytesAsync(tenantId.Value, ct);
            var maxStorageBytes = maxStorageMb * BytesPerMegabyte;

            if (usedBytes > maxStorageBytes - request.Size)
            {
                return Result.Failure<StartUploadSessionResult>(
                    Error.Validation(
                        ErrorCodes.QuotaExceeded,
                        $"The upload would exceed the edition storage limit of {maxStorageMb} MB."
                    )
                );
            }
        }

        var sessionId = Guid.NewGuid();
        var tempDir = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "temp",
            sessionId.ToString()
        );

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
                ownerResult.Owner?.EntityId
            );

            var metadataPath = Path.Combine(tempDir, "metadata.json");
            var json = JsonSerializer.Serialize(metadata);
            await File.WriteAllTextAsync(metadataPath, json, ct);

            return Result<StartUploadSessionResult>.Success(
                new StartUploadSessionResult(sessionId)
            );
        }
        catch
        {
            TryDeleteDirectory(tempDir);
            return Result.Failure<StartUploadSessionResult>(
                Error.Problem(
                    ErrorCodes.FileUploadFailed,
                    "Unable to initialize the upload session."
                )
            );
        }
    }

    /// <summary>
    /// Validates the scalar properties of the start upload session command.
    /// </summary>
    /// <param name="request">The command to validate.</param>
    /// <returns>An error describing the first invalid field, or null if all fields are valid.</returns>
    private static Error? Validate(StartUploadSessionCommand request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "The file name is required and must not exceed 200 characters."
            );
        }

        var extension = Path.GetExtension(request.Name);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "The file extension is missing or not allowed."
            );
        }

        if (string.IsNullOrWhiteSpace(request.ContentType) || request.ContentType.Length > 100)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "The content type is required and must not exceed 100 characters."
            );
        }

        if (request.Size <= 0)
        {
            return Error.Validation(
                ErrorCodes.Range,
                "The declared file size must be greater than zero."
            );
        }

        if (
            request.TotalChunks <= 0
            || request.TotalChunks > MaxAllowedChunks
            || request.TotalChunks > request.Size
        )
        {
            return Error.Validation(
                ErrorCodes.Range,
                $"The total chunk count must be between 1 and {MaxAllowedChunks}, and cannot exceed the declared byte size."
            );
        }

        return null;
    }

    /// <summary>
    /// Safely attempts to clean up a staging directory following a failed session initialization.
    /// </summary>
    /// <param name="path">The file system path to remove.</param>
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
            // Best-effort cleanup; abandoned staging folders are purged by scheduled background maintenance.
        }
    }
}

/// <summary>
/// Metadata for an active upload session, persisted to disk between chunk uploads
/// and retrieved upon session completion.
/// </summary>
/// <param name="TenantId">The tenant owning the session.</param>
/// <param name="Name">The original filename.</param>
/// <param name="ContentType">The MIME content type.</param>
/// <param name="Size">The declared total size in bytes.</param>
/// <param name="TotalChunks">The total chunk count.</param>
/// <param name="FolderId">The optional destination folder identifier.</param>
/// <param name="OwnerEntityTypeKey">
/// The canonical owner entity type key previously validated at session initiation, or null for general library assets.
/// </param>
/// <param name="OwnerEntityId">
/// The decrypted owner entity identifier previously validated at session initiation, or null for general library assets.
/// </param>
/// <summary>
/// Represents the UploadSessionMetadata type.
/// </summary>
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
