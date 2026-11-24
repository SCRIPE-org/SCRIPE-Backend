namespace Core.Application.Abstractions;

/// <summary>
/// Deduplicated session-minting contract for public pre-authentication assets
/// (e.g. tenant branding logos/favicons and SSO provider icons), preventing
/// unauthenticated cache/Redis amplification on repeated public discovery requests.
/// </summary>
public interface IPublicDownloadSessionService
{
    /// <summary>
    /// Returns a reusable cached download session identifier for <paramref name="filePath"/>,
    /// minting a new session only when no active cached session exists.
    /// </summary>
    /// <param name="filePath">Stored relative file path.</param>
    /// <param name="expiration">Optional session expiration duration.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>An active download session identifier.</returns>
    Task<string> GetOrCreatePublicSessionAsync(
        string filePath,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    );
}
