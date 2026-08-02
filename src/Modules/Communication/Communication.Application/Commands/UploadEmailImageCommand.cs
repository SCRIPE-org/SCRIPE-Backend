using System.IO;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Communication.Application.Commands;

/// <summary>
/// Command to upload an image for email embedding.
/// </summary>
public record UploadEmailImageCommand(string FileName, Stream ContentStream) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Communication.Enabled";
}

/// <summary>
/// Handler for UploadEmailImageCommand.
/// </summary>
public sealed class UploadEmailImageCommandHandler : IRequestHandler<UploadEmailImageCommand, Result<string>>
{
    private readonly IFileService _fileService;

    public UploadEmailImageCommandHandler(IFileService fileService)
    {
        _fileService = fileService;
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
        return Result<string>.Success(url);
    }
}
