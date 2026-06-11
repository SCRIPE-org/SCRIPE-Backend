
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace API.Middleware;

/// <summary>
/// Middleware to add ETag headers for response caching.
/// P0.6: Skips responses > 5MB and streaming responses to avoid excessive memory usage.
/// Uses SHA256 instead of MD5 for security compliance.
/// </summary>
public sealed class ETagMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ETagMiddleware> _logger;

    // P0.6: Skip ETag computation for responses larger than 5MB
    private const long MaxETagBodySize = 5 * 1024 * 1024;

    public ETagMiddleware(RequestDelegate next, ILogger<ETagMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Only apply to GET requests
        if (context.Request.Method != HttpMethod.Get.Method)
        {
            await _next(context);
            return;
        }

        // P0.6: Skip for event streams, WebSocket upgrades, and file downloads
        if (
            context.Request.Headers.Accept.ToString().Contains("text/event-stream")
            || context.WebSockets.IsWebSocketRequest
        )
        {
            await _next(context);
            return;
        }

        // Buffer the response
        var originalStream = context.Response.Body;
        using var memoryStream = new MemoryStream();
        context.Response.Body = memoryStream;

        await _next(context);

        // Only apply to successful responses with content within size limit
        if (
            context.Response.StatusCode == StatusCodes.Status200OK
            && memoryStream.Length > 0
            && memoryStream.Length <= MaxETagBodySize
            && !context.Response.Headers.ContainsKey("Content-Disposition")
        ) // Skip file downloads
        {
            memoryStream.Seek(0, SeekOrigin.Begin);

            // P0.6: Use SHA256 (MD5 is not FIPS-compliant in some environments)
            var hash = SHA256.HashData(memoryStream.ToArray());
            var etag = $"\"{Convert.ToHexString(hash)[..16]}\""; // First 16 hex chars (64 bits)
            context.Response.Headers.ETag = etag;

            // Check If-None-Match header
            if (
                context.Request.Headers.TryGetValue("If-None-Match", out var requestETag)
                && requestETag == etag
            )
            {
                context.Response.StatusCode = StatusCodes.Status304NotModified;
                context.Response.Body = originalStream;
                context.Response.ContentLength = 0;
                return;
            }
        }

        // Copy buffered response to original stream
        memoryStream.Seek(0, SeekOrigin.Begin);
        context.Response.Body = originalStream;
        await memoryStream.CopyToAsync(originalStream);
    }
}
