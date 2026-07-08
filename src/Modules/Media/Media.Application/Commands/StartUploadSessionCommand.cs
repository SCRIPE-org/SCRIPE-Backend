using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;

namespace Media.Application.Commands;

public record StartUploadSessionCommand(
    Guid TenantId,
    string Name,
    string ContentType,
    long Size,
    int TotalChunks,
    Guid? FolderId
) : ICommand<StartUploadSessionResult>;

public record StartUploadSessionResult(Guid SessionId);

public sealed class StartUploadSessionCommandHandler : IRequestHandler<StartUploadSessionCommand, Result<StartUploadSessionResult>>
{
    public async Task<Result<StartUploadSessionResult>> Handle(StartUploadSessionCommand request, CancellationToken ct)
    {
        var sessionId = Guid.NewGuid();
        var tempDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "temp", sessionId.ToString());

        try
        {
            if (!Directory.Exists(tempDir))
            {
                Directory.CreateDirectory(tempDir);
            }

            var metadata = new UploadSessionMetadata(
                request.TenantId,
                request.Name,
                request.ContentType,
                request.Size,
                request.TotalChunks,
                request.FolderId
            );

            var metadataPath = Path.Combine(tempDir, "metadata.json");
            var json = JsonSerializer.Serialize(metadata);
            await File.WriteAllTextAsync(metadataPath, json, ct);

            return Result<StartUploadSessionResult>.Success(new StartUploadSessionResult(sessionId));
        }
        catch (Exception ex)
        {
            return Result.Failure<StartUploadSessionResult>(Error.Problem($"Failed to initialize upload session: {ex.Message}"));
        }
    }
}

public record UploadSessionMetadata(
    Guid TenantId,
    string Name,
    string ContentType,
    long Size,
    int TotalChunks,
    Guid? FolderId
);
