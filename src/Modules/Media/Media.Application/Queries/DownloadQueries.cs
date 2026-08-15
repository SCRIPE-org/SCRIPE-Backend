using System;
using System.IO;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Domain.Entities;
using Microsoft.EntityFrameworkCore;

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
/// Asks whether the current caller is allowed to read the file at
/// <paramref name="FilePath"/>.
/// </summary>
/// <remarks>
/// Files are stored flat as <c>{guid}.{ext}</c> with no per-tenant folder, so
/// the storage layout encodes no boundary and an unguessable name was the only
/// thing protecting a download. This resolves the path back to its
/// <c>MediaFile</c> row through the tenant-filtered DbContext: if the row
/// belongs to another tenant the global query filter hides it and the answer is
/// false, which the controller surfaces as 404.
///
/// A <c>MediaFile</c> row with a null <c>TenantId</c> is the one deliberate
/// exception: <c>BaseDbContext</c>'s tenant filter treats null as visible to
/// every caller, including a fully anonymous one. This is used on purpose for
/// tenant branding logos/favicons (already public by design on the
/// unauthenticated login page) and system-wide default branding assets — see
/// <c>IMediaFileRegistrar</c>. Every other file keeps a concrete owning
/// <c>TenantId</c> and stays tenant-isolated as described above.
/// </remarks>
public record CanAccessFileQuery(string FilePath) : IQuery<bool>;

/// <summary>
/// Handler for download queries and commands.
/// </summary>
public sealed class DownloadQueryHandler :
    IRequestHandler<GetDownloadInfoQuery, DownloadInfo?>,
    IRequestHandler<GetFileStreamQuery, Stream?>,
    IRequestHandler<CreateDownloadSessionCommand, Result<string>>,
    IRequestHandler<ValidateSessionQuery, string?>,
    IRequestHandler<CanAccessFileQuery, bool>
{
    private readonly IDownloadService _downloadService;
    private readonly IRepository<MediaFile, Guid> _mediaFiles;

    /// <summary>
    /// Initializes a new instance of the <see cref="DownloadQueryHandler"/> class.
    /// </summary>
    public DownloadQueryHandler(
        IDownloadService downloadService,
        IRepository<MediaFile, Guid> mediaFiles)
    {
        _downloadService = downloadService;
        _mediaFiles = mediaFiles;
    }

    /// <inheritdoc />
    public async Task<bool> Handle(CanAccessFileQuery request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.FilePath))
            return false;

        // Normalise separators so a Windows-style path and a URL-style path
        // resolve to the same stored value. MediaFilePathNormalizer is the
        // single source of truth for this shape — anything that writes
        // StoragePath/PublicUrl (e.g. IMediaFileRegistrar) must use the exact
        // same transform, since only this side of the comparison is normalized.
        var needle = MediaFilePathNormalizer.Normalize(request.FilePath);

        // AsNoTracking() — NOT AsNoTrackingIgnoreFilters(): the global tenant
        // filter is the authorization check here.
        return await _mediaFiles
            .AsNoTracking()
            .AnyAsync(f => f.StoragePath == needle || f.PublicUrl == needle, ct);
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

