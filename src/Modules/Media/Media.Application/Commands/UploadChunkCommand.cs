using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Application.DTOs;
using Media.Domain.Entities;

namespace Media.Application.Commands;

/// <summary>
/// Command to upload a single chunk of a file.
/// </summary>
public record UploadChunkCommand(
    Guid SessionId,
    int ChunkIndex,
    byte[] ChunkData
) : ICommand<UploadChunkResult>, IRequireFeature
{
    public string RequiredFeatureName => "Media.Enabled";
}

/// <summary>
/// Result of uploading a file chunk.
/// </summary>
public record UploadChunkResult(bool IsComplete, Guid? FileId, MediaFileResponse? FileResponse);

/// <summary>
/// Handler for UploadChunkCommand.
/// </summary>
public sealed class UploadChunkCommandHandler : IRequestHandler<UploadChunkCommand, Result<UploadChunkResult>>
{
    private readonly IRepository<MediaFile, Guid> _repository;
    private readonly IMediaUnitOfWork _unitOfWork;

    public UploadChunkCommandHandler(IRepository<MediaFile, Guid> repository, IMediaUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<UploadChunkResult>> Handle(UploadChunkCommand request, CancellationToken ct)
    {
        var tempDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "temp", request.SessionId.ToString());
        if (!Directory.Exists(tempDir))
        {
            return Result.Failure<UploadChunkResult>(Error.NotFound("Upload session not found or expired."));
        }

        try
        {
            // 1. Write the current chunk to file
            var chunkPath = Path.Combine(tempDir, $"chunk_{request.ChunkIndex}");
            await File.WriteAllBytesAsync(chunkPath, request.ChunkData, ct);

            // 2. Load metadata to check progress
            var metadataPath = Path.Combine(tempDir, "metadata.json");
            if (!File.Exists(metadataPath))
            {
                return Result.Failure<UploadChunkResult>(Error.Validation("Session metadata is missing."));
            }

            var json = await File.ReadAllTextAsync(metadataPath, ct);
            var metadata = JsonSerializer.Deserialize<UploadSessionMetadata>(json);
            if (metadata == null)
            {
                return Result.Failure<UploadChunkResult>(Error.Validation("Failed to deserialize session metadata."));
            }

            // 3. Verify if all chunks exist
            bool allChunksPresent = true;
            for (int i = 0; i < metadata.TotalChunks; i++)
            {
                var path = Path.Combine(tempDir, $"chunk_{i}");
                if (!File.Exists(path))
                {
                    allChunksPresent = false;
                    break;
                }
            }

            if (!allChunksPresent)
            {
                return Result<UploadChunkResult>.Success(new UploadChunkResult(false, null, null));
            }

            // 4. Merge all chunks into a final file
            var fileId = Guid.NewGuid();
            var uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", metadata.TenantId.ToString());
            if (!Directory.Exists(uploadDir))
            {
                Directory.CreateDirectory(uploadDir);
            }

            var sanitizedName = string.Concat(metadata.Name.Split(Path.GetInvalidFileNameChars()));
            var extension = Path.GetExtension(sanitizedName);
            var finalFileName = $"{fileId}{extension}";
            var finalFilePath = Path.Combine(uploadDir, finalFileName);

            using (var outputStream = new FileStream(finalFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, true))
            {
                for (int i = 0; i < metadata.TotalChunks; i++)
                {
                    var path = Path.Combine(tempDir, $"chunk_{i}");
                    using (var inputStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true))
                    {
                        await inputStream.CopyToAsync(outputStream, ct);
                    }
                }
            }

            // 5. Create database record
            var publicUrl = $"/uploads/{metadata.TenantId}/{finalFileName}";
            var mediaFile = new MediaFile
            {
                Id = fileId,
                Name = metadata.Name,
                FileName = finalFileName,
                ContentType = metadata.ContentType,
                Size = new FileInfo(finalFilePath).Length,
                StoragePath = finalFilePath,
                PublicUrl = publicUrl,
                FolderId = metadata.FolderId,
                TenantId = metadata.TenantId,
                CreatedAt = DateTime.UtcNow
            };

            await _repository.AddAsync(mediaFile, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            // 6. Clean up temporary chunk files
            try
            {
                Directory.Delete(tempDir, true);
            }
            catch
            {
                // Non-blocking fallback for cleanup
            }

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
        catch (Exception ex)
        {
            return Result.Failure<UploadChunkResult>(Error.Problem($"Failed to process chunk or merge file: {ex.Message}"));
        }
    }
}
