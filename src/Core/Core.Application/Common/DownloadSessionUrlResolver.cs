using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Core.Application.Common;

/// <summary>
/// Resolves a raw stored file path into a URL an anonymous, pre-auth caller
/// can actually load. /api/files/* and DownloadsController.CreateSession both
/// require [Authorize], so a raw storage path is dead weight on any
/// [AllowAnonymous] response (e.g. pre-login branding or SSO provider icons).
/// Mints a download session directly against <see cref="IDownloadService"/>
/// — bypassing the mediator pipeline, since AstraFlow's FeatureCheckBehavior
/// rejects any IRequireFeature command (CreateDownloadSessionCommand is one)
/// from a tenant-less caller, which every anonymous pre-login visitor is by
/// definition — and returns the session URL in its place. Falls back to the
/// original value on null/empty input, an already-absolute URL, or a mint
/// failure, so a session-service hiccup never blocks the caller's response.
/// </summary>
public static class DownloadSessionUrlResolver
{
    public static async Task<string?> ToSessionUrlAsync(
        IDownloadService downloadService,
        string? filePath,
        TimeSpan expiration,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return filePath;
        }

        if (
            filePath.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || filePath.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        )
        {
            return filePath;
        }

        try
        {
            var sessionId =
                downloadService is IPublicDownloadSessionService publicSessionService
                    ? await publicSessionService.GetOrCreatePublicSessionAsync(
                        filePath,
                        expiration,
                        ct
                    )
                    : await downloadService.CreateDownloadSessionAsync(filePath, expiration, ct);
            return $"/api/v1/downloads/session/{sessionId}";
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Failed to mint an anonymous download session for {FilePath} — returning the raw path instead.",
                filePath
            );
            return filePath;
        }
    }
}
