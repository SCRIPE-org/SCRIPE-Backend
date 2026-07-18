using System;
using System.IO;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Media.Application.Queries;

/// <summary>
/// Query to retrieve download information for a file.
/// </summary>
public record GetDownloadInfoQuery(string FilePath) : IQuery<DownloadInfo?>;

/// <summary>
/// Query to retrieve a file stream for a specific byte range.
/// </summary>
public record GetFileStreamQuery(string FilePath, long? RangeStart, long? RangeEnd) : IQuery<Stream?>;

/// <summary>
/// Command to create a temporary download session.
/// </summary>
public record CreateDownloadSessionCommand(string FilePath, TimeSpan Expiration)
    : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Media.Enabled";
}

/// <summary>
/// Query to validate a temporary download session and retrieve the corresponding file path.
/// </summary>
public record ValidateSessionQuery(string SessionId) : IQuery<string?>;

/// <summary>
/// Handler for download queries and commands.
/// </summary>
public sealed class DownloadQueryHandler : 
    IRequestHandler<GetDownloadInfoQuery, DownloadInfo?>,
    IRequestHandler<GetFileStreamQuery, Stream?>,
    IRequestHandler<CreateDownloadSessionCommand, Result<string>>,
    IRequestHandler<ValidateSessionQuery, string?>
{
    private readonly IDownloadService _downloadService;

    /// <summary>
    /// Initializes a new instance of the <see cref="DownloadQueryHandler"/> class.
    /// </summary>
    public DownloadQueryHandler(IDownloadService downloadService)
    {
        _downloadService = downloadService;
    }

    /// <summary>
    /// Handles the request to retrieve download information.
    /// </summary>
    public async Task<DownloadInfo?> Handle(GetDownloadInfoQuery request, CancellationToken ct)
    {
        return await _downloadService.GetDownloadInfoAsync(request.FilePath, ct);
    }

    /// <summary>
    /// Handles the request to retrieve a file stream.
    /// </summary>
    public async Task<Stream?> Handle(GetFileStreamQuery request, CancellationToken ct)
    {
        return await _downloadService.GetFileStreamAsync(request.FilePath, request.RangeStart, request.RangeEnd, ct);
    }

    /// <summary>
    /// Handles the command to create a download session.
    /// </summary>
    public async Task<Result<string>> Handle(CreateDownloadSessionCommand request, CancellationToken ct)
    {
        var sessionId = await _downloadService.CreateDownloadSessionAsync(request.FilePath, request.Expiration, ct);
        return Result<string>.Success(sessionId);
    }

    /// <summary>
    /// Handles the query to validate a session.
    /// </summary>
    public async Task<string?> Handle(ValidateSessionQuery request, CancellationToken ct)
    {
        return await _downloadService.ValidateSessionAsync(request.SessionId, ct);
    }
}

