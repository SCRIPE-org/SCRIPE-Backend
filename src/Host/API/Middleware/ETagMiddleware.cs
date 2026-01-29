using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace API.Middleware;

/// <summary>
/// Middleware to add ETag headers for response caching.
/// </summary>
public sealed class ETagMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ETagMiddleware> _logger;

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

        // Buffer the response
        var originalStream = context.Response.Body;
        using var memoryStream = new MemoryStream();
        context.Response.Body = memoryStream;

        await _next(context);

        // Only apply to successful responses with content
        if (context.Response.StatusCode == StatusCodes.Status200OK && memoryStream.Length > 0)
        {
            memoryStream.Seek(0, SeekOrigin.Begin);
            var responseBytes = memoryStream.ToArray();

            // Generate ETag from content hash
            var etag = GenerateETag(responseBytes);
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

    private static string GenerateETag(byte[] content)
    {
        var hash = MD5.HashData(content);
        var hashString = Convert.ToHexString(hash);
        return $"\"{hashString}\"";
    }
}
