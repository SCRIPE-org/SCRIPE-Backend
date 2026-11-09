using System.IO;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Communication.Application.Commands;

/// <summary>
/// Result details for email attachment upload.
/// </summary>
public record UploadEmailAttachmentResult(
    string FileName,
    long Size,
    string Url,
    string ContentType
);

/// <summary>
/// Command to upload a file attachment for an email.
/// </summary>
public record UploadEmailAttachmentCommand(
    string FileName,
    long Size,
    string ContentType,
    Stream ContentStream
) : ICommand<UploadEmailAttachmentResult>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Communication.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public bool IsResponseCacheable => false;
}

/// <summary>
/// Handler for UploadEmailAttachmentCommand.
/// </summary>
public sealed class UploadEmailAttachmentCommandHandler
    : IRequestHandler<UploadEmailAttachmentCommand, Result<UploadEmailAttachmentResult>>
{
    private readonly IFileService _fileService;
    private readonly IMediaFileRegistrar _mediaFileRegistrar;
    private readonly ICurrentUser _currentUser;

    public UploadEmailAttachmentCommandHandler(
        IFileService fileService,
        IMediaFileRegistrar mediaFileRegistrar,
        ICurrentUser currentUser
    )
    {
        _fileService = fileService;
        _mediaFileRegistrar = mediaFileRegistrar;
        _currentUser = currentUser;
    }

    public async Task<Result<UploadEmailAttachmentResult>> Handle(
        UploadEmailAttachmentCommand request,
        CancellationToken ct
    )
    {
        var uniqueFileName = _fileService.GenerateUniqueFileName(request.FileName);
        var url = await _fileService.SaveFileAsync(
            request.ContentStream,
            request.FileName,
            "email-attachments",
            uniqueFileName
        );

        // Makes the attachment discoverable via CanAccessFileQuery/DownloadsController.
        await _mediaFileRegistrar.RegisterAsync(
            new MediaFileRegistration(
                Name: Path.GetFileNameWithoutExtension(request.FileName),
                FileName: uniqueFileName,
                ContentType: request.ContentType,
                Size: request.Size,
                StoragePath: url,
                PublicUrl: url,
                TenantId: _currentUser.EffectiveTenantId
            ),
            ct
        );

        return Result<UploadEmailAttachmentResult>.Success(
            new UploadEmailAttachmentResult(
                request.FileName,
                request.Size,
                url,
                request.ContentType
            )
        );
    }
}
