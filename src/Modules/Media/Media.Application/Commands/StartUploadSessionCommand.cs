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
public record StartUploadSessionCommand(
    Guid TenantId,
    string Name,
    string ContentType,
    long Size,
    int TotalChunks,
    Guid? FolderId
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
    ICurrentUser currentUser)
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
                request.FolderId);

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
/// Metadata for an active upload session.
/// </summary>
public record UploadSessionMetadata(
    Guid TenantId,
    string Name,
    string ContentType,
    long Size,
    int TotalChunks,
    Guid? FolderId
);
