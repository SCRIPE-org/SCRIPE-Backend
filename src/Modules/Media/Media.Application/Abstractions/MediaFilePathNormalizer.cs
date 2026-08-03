namespace Media.Application.Abstractions;

/// <summary>
/// Single source of truth for the path shape <c>CanAccessFileQuery</c> matches
/// against. A requested <c>FilePath</c> is normalized before comparison
/// (<c>DownloadQueries.cs</c>), but the stored <c>MediaFile.StoragePath</c>/
/// <c>PublicUrl</c> values are compared as-is, never re-normalized — so
/// anything that writes those columns must pre-normalize with this exact
/// transform, or a value saved with a leading slash (e.g. everything
/// <c>IFileService.SaveFileAsync</c> returns, such as
/// <c>/api/files/tenant-logos/acme_logo.png</c>) will never match the needle
/// a lookup derives from that same string.
/// </summary>
public static class MediaFilePathNormalizer
{
    /// <summary>
    /// Normalizes backslashes to forward slashes and trims a leading slash, so
    /// a Windows-style path, a URL-style path, and their stored counterpart all
    /// resolve to the same comparable value.
    /// </summary>
    public static string Normalize(string path) => path.Replace('\\', '/').TrimStart('/');
}
