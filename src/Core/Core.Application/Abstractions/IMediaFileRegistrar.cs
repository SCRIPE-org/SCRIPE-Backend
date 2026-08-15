namespace Core.Application.Abstractions;

/// <summary>
/// Registers a file already written to storage via <see cref="IFileService"/> or
/// <see cref="IImageService"/> so it becomes visible to the Media module's
/// tenant-scoped access check (<c>CanAccessFileQuery</c>) and therefore
/// downloadable through the session-based download flow
/// (<c>DownloadsController</c>).
/// </summary>
/// <remarks>
/// Non-Media modules must not depend on Media's <c>MediaFile</c> entity or
/// repository directly — every module's Application project only references
/// its own Domain project plus <c>Core.Application</c>, never another module's
/// Application project. This neutral port keeps that boundary intact: it is
/// implemented by the Media module (see <c>Media.Infrastructure</c>) and wired
/// into the shared DI container, following the same shape already used for
/// <c>ITenantInfoResolver</c>/<c>ITenantAdminEmailResolver</c> (port here,
/// adapter in the owning module).
/// </remarks>
public interface IMediaFileRegistrar
{
    /// <summary>
    /// Best-effort: records file metadata for later access-control lookups.
    /// Implementations must not throw — a registration failure must never fail
    /// the upload operation that already completed and already returned its
    /// URL to the caller. Failures are logged instead.
    /// </summary>
    Task RegisterAsync(MediaFileRegistration registration, CancellationToken ct = default);
}

/// <summary>
/// Neutral description of a file saved outside the Media module's own
/// chunked-upload flow (e.g. via <see cref="IFileService.SaveFileAsync"/> or
/// <see cref="IImageService.ProcessAndSaveAsync"/>), for registration through
/// <see cref="IMediaFileRegistrar"/>.
/// </summary>
/// <param name="Name">Display name (e.g. original file name without extension).</param>
/// <param name="FileName">Stored file name.</param>
/// <param name="ContentType">MIME content type.</param>
/// <param name="Size">Size in bytes.</param>
/// <param name="StoragePath">Value matched against a requested download path.</param>
/// <param name="PublicUrl">
/// The URL returned by the file-saving call — this is what callers store in
/// entity fields and later pass back as the download session's file path, so
/// it must be recorded verbatim.
/// </param>
/// <param name="TenantId">
/// Owning tenant. Pass <see langword="null"/> only for a genuinely
/// tenant-global asset (tenant branding logo/favicon, or any asset uploaded
/// with no tenant context at all) — see the remarks on
/// <c>MediaFile.TenantId</c>. Never fabricate a tenant id and never default to
/// null for anything that isn't meant to be publicly/cross-tenant visible.
/// </param>
/// <param name="FolderId">Optional Media folder to file this under.</param>
public sealed record MediaFileRegistration(
    string Name,
    string FileName,
    string ContentType,
    long Size,
    string StoragePath,
    string PublicUrl,
    Guid? TenantId,
    Guid? FolderId = null);
