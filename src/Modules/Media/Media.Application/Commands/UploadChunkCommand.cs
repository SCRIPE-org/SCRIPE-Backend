using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Application.DTOs;
using Media.Domain.Entities;

namespace Media.Application.Commands;

/// <summary>
/// Command to upload a single chunk of a file.
/// </summary>
public record UploadChunkCommand(Guid SessionId, int ChunkIndex, byte[] ChunkData)
    : ICommand<UploadChunkResult>,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Media.Enabled";
}

/// <summary>
/// Result of uploading a file chunk.
/// </summary>
public record UploadChunkResult(bool IsComplete, Guid? FileId, MediaFileResponse? FileResponse);

/// <summary>
/// Handler for <see cref="UploadChunkCommand"/>.
/// </summary>
public sealed class UploadChunkCommandHandler(
    IRepository<MediaFile, Guid> repository,
    IMediaUnitOfWork unitOfWork,
    IFeatureChecker featureChecker,
    IMediaStorageUsageReader storageUsageReader,
    ICurrentUser currentUser
) : IRequestHandler<UploadChunkCommand, Result<UploadChunkResult>>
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

    private static readonly Dictionary<string, string> CanonicalContentTypes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".svg"] = "image/svg+xml",
        [".ico"] = "image/x-icon",
        [".mp4"] = "video/mp4",
        [".webm"] = "video/webm",
        [".mov"] = "video/quicktime",
        [".ogg"] = "audio/ogg",
        [".pdf"] = "application/pdf",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
    };

    private static readonly Dictionary<string, byte[][]> MagicBytes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["jpg"] = [new byte[] { 0xFF, 0xD8, 0xFF }],
        ["jpeg"] = [new byte[] { 0xFF, 0xD8, 0xFF }],
        ["png"] = [new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }],
        ["gif"] =
        [
            new byte[] { 0x47, 0x49, 0x46, 0x38, 0x37, 0x61 },
            new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 },
        ],
        ["pdf"] = [new byte[] { 0x25, 0x50, 0x44, 0x46 }],
        ["webp"] = [new byte[] { 0x52, 0x49, 0x46, 0x46 }],
        ["ico"] = [new byte[] { 0x00, 0x00, 0x01, 0x00 }],
        ["webm"] = [new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }],
        ["ogg"] = [new byte[] { 0x4F, 0x67, 0x67, 0x53 }],
        ["docx"] = [new byte[] { 0x50, 0x4B, 0x03, 0x04 }],
        ["xlsx"] = [new byte[] { 0x50, 0x4B, 0x03, 0x04 }],
        ["pptx"] = [new byte[] { 0x50, 0x4B, 0x03, 0x04 }],
        ["doc"] = [new byte[] { 0xD0, 0xCF, 0x11, 0xE0 }],
        ["xls"] = [new byte[] { 0xD0, 0xCF, 0x11, 0xE0 }],
    };

    public async Task<Result<UploadChunkResult>> Handle(
        UploadChunkCommand request,
        CancellationToken ct
    )
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Result.Failure<UploadChunkResult>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.")
            );
        }

        var tempDir = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "temp",
            request.SessionId.ToString()
        );
        var metadataPath = Path.Combine(tempDir, "metadata.json");

        if (!Directory.Exists(tempDir) || !File.Exists(metadataPath))
        {
            return SessionNotFound();
        }

        string? finalFilePath = null;

        try
        {
            var json = await File.ReadAllTextAsync(metadataPath, ct);
            var metadata = JsonSerializer.Deserialize<UploadSessionMetadata>(json);

            // Use the same response for absent and foreign sessions to avoid identifier enumeration.
            if (metadata is null || metadata.TenantId != tenantId.Value)
            {
                return SessionNotFound();
            }

            if (metadata.TotalChunks <= 0 || metadata.TotalChunks > MaxAllowedChunks)
            {
                return Result.Failure<UploadChunkResult>(
                    Error.Validation(
                        ErrorCodes.Range,
                        $"The total chunk count must be between 1 and {MaxAllowedChunks}."
                    )
                );
            }

            var initialSanitizedName = string.Concat(
                metadata.Name.Split(Path.GetInvalidFileNameChars())
            );
            var initialExtension = Path.GetExtension(initialSanitizedName);
            if (
                string.IsNullOrWhiteSpace(initialExtension)
                || !AllowedExtensions.Contains(initialExtension)
            )
            {
                return Result.Failure<UploadChunkResult>(
                    Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "The file extension is missing or not allowed."
                    )
                );
            }

            if (request.ChunkIndex < 0 || request.ChunkIndex >= metadata.TotalChunks)
            {
                return Result.Failure<UploadChunkResult>(
                    Error.Validation(
                        ErrorCodes.Range,
                        "The chunk index is outside the upload session range."
                    )
                );
            }

            if (request.ChunkData.Length == 0)
            {
                return Result.Failure<UploadChunkResult>(
                    Error.Validation(ErrorCodes.Required, "Chunk data is required.")
                );
            }

            long bytesInOtherChunks = 0;
            for (var index = 0; index < metadata.TotalChunks; index++)
            {
                ct.ThrowIfCancellationRequested();
                if (index == request.ChunkIndex)
                {
                    continue;
                }

                var existingChunkPath = Path.Combine(tempDir, $"chunk_{index}");
                if (File.Exists(existingChunkPath))
                {
                    bytesInOtherChunks += new FileInfo(existingChunkPath).Length;
                }
            }

            if (bytesInOtherChunks > metadata.Size - request.ChunkData.LongLength)
            {
                return Result.Failure<UploadChunkResult>(
                    Error.Validation(
                        ErrorCodes.FileTooLarge,
                        "The uploaded chunks exceed the file size declared for this session."
                    )
                );
            }

            var chunkPath = Path.Combine(tempDir, $"chunk_{request.ChunkIndex}");
            await File.WriteAllBytesAsync(chunkPath, request.ChunkData, ct);

            long uploadedBytes = 0;
            for (var index = 0; index < metadata.TotalChunks; index++)
            {
                ct.ThrowIfCancellationRequested();
                var path = Path.Combine(tempDir, $"chunk_{index}");
                if (!File.Exists(path))
                {
                    return Result<UploadChunkResult>.Success(
                        new UploadChunkResult(false, null, null)
                    );
                }

                uploadedBytes += new FileInfo(path).Length;
            }

            if (uploadedBytes != metadata.Size)
            {
                return Result.Failure<UploadChunkResult>(
                    Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "The uploaded byte count does not match the file size declared for this session."
                    )
                );
            }

            var quotaError = await CheckCompletionQuotasAsync(metadata, ct);
            if (quotaError is not null)
            {
                return Result.Failure<UploadChunkResult>(quotaError);
            }

            var fileId = Guid.NewGuid();
            var uploadDir = Path.Combine(
                Directory.GetCurrentDirectory(),
                "wwwroot",
                "uploads",
                metadata.TenantId.ToString()
            );
            Directory.CreateDirectory(uploadDir);

            var sanitizedName = initialSanitizedName;
            var extension = initialExtension;
            var finalFileName = $"{fileId}{extension}";
            finalFilePath = Path.Combine(uploadDir, finalFileName);

            await using (
                var outputStream = new FileStream(
                    finalFilePath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    4096,
                    useAsync: true
                )
            )
            {
                for (var index = 0; index < metadata.TotalChunks; index++)
                {
                    ct.ThrowIfCancellationRequested();
                    var path = Path.Combine(tempDir, $"chunk_{index}");
                    await using var inputStream = new FileStream(
                        path,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.Read,
                        4096,
                        useAsync: true
                    );
                    await inputStream.CopyToAsync(outputStream, ct);
                }
            }

            if (extension.Equals(".svg", StringComparison.OrdinalIgnoreCase))
            {
                string sanitizedSvg;
                try
                {
                    var rawSvg = await File.ReadAllTextAsync(finalFilePath, Encoding.UTF8, ct);
                    sanitizedSvg = SanitizeSvgContent(rawSvg);
                }
                catch (XmlException)
                {
                    TryDeleteFile(finalFilePath);
                    return Result.Failure<UploadChunkResult>(
                        Error.Validation(
                            ErrorCodes.ValidationFailed,
                            "SVG content could not be parsed as XML and was rejected."
                        )
                    );
                }

                var sanitizedBytes = Encoding.UTF8.GetBytes(sanitizedSvg);
                await File.WriteAllBytesAsync(finalFilePath, sanitizedBytes, ct);
                uploadedBytes = sanitizedBytes.LongLength;
            }
            else
            {
                await using var validationStream = new FileStream(
                    finalFilePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    4096,
                    useAsync: true
                );
                if (!ValidateMagicBytes(validationStream, extension.TrimStart('.')))
                {
                    await validationStream.DisposeAsync();
                    TryDeleteFile(finalFilePath);
                    return Result.Failure<UploadChunkResult>(
                        Error.Validation(
                            ErrorCodes.ValidationFailed,
                            "The uploaded file content does not match its declared extension."
                        )
                    );
                }
            }

            var canonicalContentType = CanonicalContentTypes.TryGetValue(
                extension,
                out var resolvedContentType
            )
                ? resolvedContentType
                : "application/octet-stream";

            var mediaFile = new MediaFile
            {
                Id = fileId,
                Name = metadata.Name,
                FileName = finalFileName,
                ContentType = canonicalContentType,
                Size = uploadedBytes,
                StoragePath = MediaFilePathNormalizer.Normalize(finalFilePath),
                PublicUrl = MediaFilePathNormalizer.Normalize(
                    $"/uploads/{metadata.TenantId}/{finalFileName}"
                ),
                FolderId = metadata.FolderId,
                TenantId = metadata.TenantId,

                // The owner pair (P-2), carried through from session start rather than
                // re-resolved here — see UploadSessionMetadata's doc comment. Both columns
                // come from the same metadata field pair, so a null OwnerEntityTypeKey and a
                // non-null OwnerEntityId (or vice versa) cannot happen: StartUploadSessionCommandHandler
                // only ever writes both or neither.
                OwnerEntityTypeKey = metadata.OwnerEntityTypeKey,
                OwnerEntityId = metadata.OwnerEntityId,

                CreatedAt = DateTime.UtcNow,
            };

            await repository.AddAsync(mediaFile, ct);
            await unitOfWork.SaveChangesAsync(ct);
            TryDeleteDirectory(tempDir);

            var response = new MediaFileResponse(
                mediaFile.Id,
                mediaFile.Name,
                mediaFile.FileName,
                mediaFile.ContentType,
                mediaFile.Size,
                mediaFile.PublicUrl,
                mediaFile.FolderId,
                mediaFile.CreatedAt
            );

            return Result<UploadChunkResult>.Success(new UploadChunkResult(true, fileId, response));
        }
        catch
        {
            TryDeleteFile(finalFilePath);
            return Result.Failure<UploadChunkResult>(
                Error.Problem(ErrorCodes.FileUploadFailed, "Unable to process the uploaded chunk.")
            );
        }
    }

    private async Task<Error?> CheckCompletionQuotasAsync(
        UploadSessionMetadata metadata,
        CancellationToken ct
    )
    {
        var maxFileSizeMb = await featureChecker.GetLimitAsync(
            metadata.TenantId,
            "Media.MaxFileSizeMB",
            ct
        );

        if (maxFileSizeMb >= 0 && metadata.Size > maxFileSizeMb * BytesPerMegabyte)
        {
            return Error.Validation(
                ErrorCodes.FileTooLarge,
                $"The file exceeds the edition limit of {maxFileSizeMb} MB."
            );
        }

        var maxStorageMb = await featureChecker.GetLimitAsync(
            metadata.TenantId,
            "Media.MaxStorageMB",
            ct
        );

        if (maxStorageMb < 0)
        {
            return null;
        }

        var usedBytes = await storageUsageReader.GetUsedStorageBytesAsync(metadata.TenantId, ct);
        var maxStorageBytes = maxStorageMb * BytesPerMegabyte;
        return usedBytes > maxStorageBytes - metadata.Size
            ? Error.Validation(
                ErrorCodes.QuotaExceeded,
                $"The upload would exceed the edition storage limit of {maxStorageMb} MB."
            )
            : null;
    }

    private static Result<UploadChunkResult> SessionNotFound()
    {
        return Result.Failure<UploadChunkResult>(
            Error.NotFound(ErrorCodes.NotFound, "Upload session not found or expired.")
        );
    }

    private static void TryDeleteFile(string? path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup; storage reconciliation can remove an orphan if necessary.
        }
    }

    private static bool ValidateMagicBytes(Stream stream, string extension)
    {
        if (!MagicBytes.TryGetValue(extension, out var signatures))
        {
            return true;
        }

        var maxLen = signatures.Max(s => s.Length);
        var header = new byte[maxLen];
        var bytesRead = stream.Read(header, 0, maxLen);

        return signatures.Any(sig =>
            bytesRead >= sig.Length && sig.SequenceEqual(header.Take(sig.Length))
        );
    }

    private static string SanitizeSvgContent(string svgContent)
    {
        var readerSettings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };
        using var xmlReader = XmlReader.Create(new StringReader(svgContent), readerSettings);
        var doc = XDocument.Load(xmlReader);

        var dangerousElements = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "script",
            "foreignObject",
            "iframe",
            "embed",
            "object",
            "applet",
            "meta",
            "link",
            "base",
            "set",
            "animate",
            "animateMotion",
            "animateTransform",
            "use",
            "style",
            "handler",
            "listener",
        };

        doc.Descendants().Where(e => dangerousElements.Contains(e.Name.LocalName)).Remove();

        foreach (var el in doc.Descendants())
        {
            var dangerousAttrs = el.Attributes()
                .Where(a =>
                {
                    if (a.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    var normalized = new string(
                        a.Value.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)).ToArray()
                    );

                    if (
                        normalized.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
                        || normalized.StartsWith("vbscript:", StringComparison.OrdinalIgnoreCase)
                        || normalized.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        return true;
                    }

                    if (
                        string.Equals(
                            a.Name.LocalName,
                            "attributeName",
                            StringComparison.OrdinalIgnoreCase
                        )
                        && (
                            normalized.StartsWith("on", StringComparison.OrdinalIgnoreCase)
                            || normalized.Contains("href", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(normalized, "src", StringComparison.OrdinalIgnoreCase)
                        )
                    )
                    {
                        return true;
                    }

                    return false;
                })
                .ToList();

            foreach (var attr in dangerousAttrs)
            {
                attr.Remove();
            }
        }

        return doc.ToString();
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
