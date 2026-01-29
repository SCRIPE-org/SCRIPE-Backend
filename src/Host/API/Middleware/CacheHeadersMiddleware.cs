using Microsoft.AspNetCore.Http;

namespace API.Middleware;

/// <summary>
/// Middleware to add cache control headers.
/// </summary>
public sealed class CacheHeadersMiddleware
{
    private readonly RequestDelegate _next;
    private readonly CacheHeadersOptions _options;

    public CacheHeadersMiddleware(RequestDelegate next, CacheHeadersOptions? options = null)
    {
        _next = next;
        _options = options ?? new CacheHeadersOptions();
    }

    public async Task InvokeAsync(HttpContext context)
    {
        await _next(context);

        // Don't cache non-GET requests
        if (context.Request.Method != HttpMethod.Get.Method)
        {
            return;
        }

        // Don't cache error responses
        if (context.Response.StatusCode >= 400)
        {
            return;
        }

        // Check if path matches any cached patterns
        var path = context.Request.Path.Value ?? "";

        foreach (var rule in _options.Rules)
        {
            if (path.StartsWith(rule.PathPrefix, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.Headers.CacheControl = $"public, max-age={rule.MaxAgeSeconds}";
                return;
            }
        }

        // Default: no-store for API responses
        if (path.StartsWith("/api/"))
        {
            context.Response.Headers.CacheControl = "no-store";
        }
    }
}

/// <summary>
/// Options for cache headers middleware.
/// </summary>
public sealed class CacheHeadersOptions
{
    public List<CacheRule> Rules { get; set; } =
    [
        new CacheRule("/api/files/images", 86400), // 1 day
        new CacheRule("/api/files/videos", 86400),
        new CacheRule("/api/files/pdfs", 3600), // 1 hour
    ];
}

/// <summary>
/// A cache rule for a path prefix.
/// </summary>
public sealed record CacheRule(string PathPrefix, int MaxAgeSeconds);
