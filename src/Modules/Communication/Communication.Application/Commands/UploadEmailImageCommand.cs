using System.IO;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Communication.Application.Commands;

/// <summary>
/// Command to upload an image for email embedding.
/// </summary>
public record UploadEmailImageCommand(string FileName, Stream ContentStream)
    : ICommand<string>,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.Enabled";
    public bool IsResponseCacheable => false;
}

/// <summary>
/// Handler for UploadEmailImageCommand.
/// </summary>
public sealed class UploadEmailImageCommandHandler
    : IRequestHandler<UploadEmailImageCommand, Result<string>>
{
    private readonly IFileService _fileService;
    private readonly IMediaFileRegistrar _mediaFileRegistrar;
    private readonly ICurrentUser _currentUser;

    public UploadEmailImageCommandHandler(
        IFileService fileService,
        IMediaFileRegistrar mediaFileRegistrar,
        ICurrentUser currentUser
    )
    {
        _fileService = fileService;
        _mediaFileRegistrar = mediaFileRegistrar;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(UploadEmailImageCommand request, CancellationToken ct)
    {
        var uniqueFileName = _fileService.GenerateUniqueFileName(request.FileName);
        var url = await _fileService.SaveFileAsync(
            request.ContentStream,
            request.FileName,
            "email-images",
            uniqueFileName
        );

        // Makes the embedded image discoverable via CanAccessFileQuery/DownloadsController.
        await _mediaFileRegistrar.RegisterAsync(
            new MediaFileRegistration(
                Name: Path.GetFileNameWithoutExtension(request.FileName),
                FileName: uniqueFileName,
                ContentType: _fileService.GetContentType(Path.GetExtension(request.FileName)),
                Size: request.ContentStream.CanSeek ? request.ContentStream.Length : 0,
                StoragePath: url,
                PublicUrl: url,
                TenantId: _currentUser.EffectiveTenantId
            ),
            ct
        );

        return Result<string>.Success(url);
    }
}
