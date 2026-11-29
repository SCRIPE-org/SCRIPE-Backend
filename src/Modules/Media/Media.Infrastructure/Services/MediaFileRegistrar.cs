using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Media.Infrastructure.Services;

/// <summary>
/// Media module's adapter for the cross-module <see cref="IMediaFileRegistrar"/>
/// port — the owning-module implementation, wired into DI alongside the rest of
/// the Media module (see <see cref="DependencyInjection.AddMediaModule"/>).
/// </summary>
public sealed class MediaFileRegistrar : IMediaFileRegistrar
{
    private readonly IRepository<MediaFile, Guid> _mediaFiles;
    private readonly IMediaUnitOfWork _unitOfWork;
    private readonly ILogger<MediaFileRegistrar> _logger;

    public MediaFileRegistrar(
        IRepository<MediaFile, Guid> mediaFiles,
        IMediaUnitOfWork unitOfWork,
        ILogger<MediaFileRegistrar> logger
    )
    {
        _mediaFiles = mediaFiles;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task RegisterAsync(
        MediaFileRegistration registration,
        CancellationToken ct = default
    )
    {
        try
        {
            // CanAccessFileQuery normalizes the incoming request path before
            // comparing it (MediaFilePathNormalizer.Normalize) but compares
            // StoragePath/PublicUrl as stored, with no normalization on that
            // side. Every URL IFileService/IImageService return has a leading
            // slash (e.g. "/api/files/tenant-logos/acme_logo.png"), so without
            // this the row would never match the needle a lookup derives from
            // that exact same string.
            var mediaFile = new MediaFile
            {
                Id = Guid.NewGuid(),
                Name = registration.Name,
                FileName = registration.FileName,
                ContentType = registration.ContentType,
                Size = registration.Size,
                StoragePath = MediaFilePathNormalizer.Normalize(registration.StoragePath),
                PublicUrl = MediaFilePathNormalizer.Normalize(registration.PublicUrl),
                FolderId = registration.FolderId,
                TenantId = registration.TenantId,

                // Both halves of the owner pair, or neither — read from the one
                // MediaFileOwner value rather than from two separate inputs, so a
                // half-populated pair is not representable here. That is not a
                // stylistic preference: MediaFile.OwnerEntityTypeKey's own doc
                // comment promises the pair is only ever written as a unit, and
                // CanAccessFileQuery (DownloadQueries.cs) DENIES a row with exactly
                // one half set rather than treating it as unowned. Splitting the
                // read into two independent assignments is the one way this class
                // could produce a row that check refuses outright.
                //
                // A null Owner means library-style media — folder assets, tenant
                // branding, anything with no owning record — which is the shape
                // every pre-P-2 caller registers and which must keep behaving
                // exactly as it did: null pair, tenant filter alone decides access.
                OwnerEntityTypeKey = registration.Owner?.EntityTypeKey,
                OwnerEntityId = registration.Owner?.EntityId,

                CreatedAt = DateTime.UtcNow,
            };

            await _mediaFiles.AddAsync(mediaFile, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            // Best-effort: this call site's primary operation (the file save)
            // already succeeded and already returned its URL to the caller.
            // Failing the whole request over an auxiliary ACL-lookup record
            // would be a regression — log and move on. Worst case the file
            // simply isn't reachable via the session-based download flow yet,
            // exactly as it was before this registrar existed.
            _logger.LogWarning(
                ex,
                "Failed to register MediaFile for {PublicUrl} (tenant {TenantId}) — the file was saved but will not be discoverable via CanAccessFileQuery/DownloadsController.",
                registration.PublicUrl,
                registration.TenantId
            );
        }
    }
}
