namespace API.Middleware;

/// <summary>
/// Configuration options for <see cref="CacheHeadersMiddleware"/>.
/// Private tenant upload prefixes (<c>/api/files/images</c>, <c>/api/files/videos</c>, <c>/api/files/pdfs</c>)
/// are intentionally excluded from default cache rules so tenant-scoped media is never marked <c>public</c>.
/// </summary>
public sealed class CacheHeadersOptions
{
    /// <summary>
    /// Optional prefix-based cache rules evaluated only for unauthenticated <c>GET</c>/<c>HEAD</c>
    /// responses outside strict authentication and private media paths.
    /// </summary>
    public List<CacheRule> Rules { get; set; } = [];

    /// <summary>
    /// Defines a cache duration rule for a specific URL path prefix.
    /// </summary>
    /// <param name="PathPrefix">Case-insensitive URL path prefix to match.</param>
    /// <param name="MaxAgeSeconds">Max-age directive in seconds.</param>
    /// <param name="AllowPublicCache">
    /// Whether shared/CDN caches (<c>public</c>) may store unauthenticated responses. Defaults to <c>false</c> (<c>private</c>).
    /// </param>
    public sealed record CacheRule(
        string PathPrefix,
        int MaxAgeSeconds,
        bool AllowPublicCache = false
    );
}
