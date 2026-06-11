
using System.Text;
using System.Text.Json;

namespace API.Middleware;

/// <summary>
/// Configuration options for input sanitization middleware.
/// </summary>
public class InputSanitizationOptions
{
    /// <summary>
    /// Path prefixes to exclude from sanitization (e.g., webhook endpoints
    /// that need raw payloads for HMAC signature verification).
    /// </summary>
    public string[] ExcludedPathPrefixes { get; set; } =
    [
        "/api/v1/webhooks/",            // Webhook payloads need raw body for HMAC
        "/api/stripe-webhooks",         // Stripe standard webhook — raw body required for HMAC
        "/api/stripe-connect-webhooks", // Stripe Connect webhook — raw body required for HMAC
        "/connect/",                    // OpenIddict OIDC endpoints handle their own validation
    ];

    /// <summary>
    /// Maximum request body size to sanitize (in bytes).
    /// Bodies larger than this are skipped (they may be file uploads).
    /// </summary>
    public long MaxBodySize { get; set; } = 1_048_576; // 1 MB
}

/// <summary>
/// S0.18: Backend input sanitization middleware.
///
/// Strips HTML tags from all string values in JSON request bodies.
/// This provides defense-in-depth against XSS — even if the frontend
/// fails to sanitize, the backend will strip dangerous HTML.
///
/// Strategy:
/// - Only processes JSON bodies (Content-Type: application/json)
/// - Skips GET, HEAD, OPTIONS (no body)
/// - Skips FormData / multipart (file uploads)
/// - Skips excluded paths (e.g., webhooks that need raw payloads)
/// - Recursively walks the JSON tree and HTML-encodes all string values
/// </summary>
public sealed class InputSanitizationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<InputSanitizationMiddleware> _logger;
    private readonly InputSanitizationOptions _options;

    // Matches HTML tags: <script>, </div>, <img onerror="...">, etc.
    private static readonly System.Text.RegularExpressions.Regex HtmlTagRegex =
        new(@"<[^>]*>", System.Text.RegularExpressions.RegexOptions.Compiled);

    public InputSanitizationMiddleware(
        RequestDelegate next,
        ILogger<InputSanitizationMiddleware> logger,
        InputSanitizationOptions options
    )
    {
        _next = next;
        _logger = logger;
        _options = options;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;

        // Skip safe methods (no body to sanitize)
        if (
            HttpMethods.IsGet(method)
            || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method)
        )
        {
            await _next(context);
            return;
        }

        // Skip non-JSON content types (FormData, file uploads, etc.)
        var contentType = context.Request.ContentType;
        if (string.IsNullOrEmpty(contentType) || !contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        // Skip excluded paths
        var path = context.Request.Path.Value ?? "";
        foreach (var prefix in _options.ExcludedPathPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                await _next(context);
                return;
            }
        }

        // Skip large bodies (likely not regular JSON)
        if (context.Request.ContentLength > _options.MaxBodySize)
        {
            await _next(context);
            return;
        }

        // Read and sanitize the body
        context.Request.EnableBuffering();
        var bodyText = await new StreamReader(context.Request.Body, Encoding.UTF8).ReadToEndAsync();
        context.Request.Body.Position = 0;

        if (string.IsNullOrWhiteSpace(bodyText))
        {
            await _next(context);
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(bodyText);
            var sanitizedJson = SanitizeJsonElement(doc.RootElement);

            if (sanitizedJson != null)
            {
                var sanitizedBytes = JsonSerializer.SerializeToUtf8Bytes(sanitizedJson);
                context.Request.Body = new MemoryStream(sanitizedBytes);
                context.Request.ContentLength = sanitizedBytes.Length;
            }
            else
            {
                // Reset stream position for downstream
                context.Request.Body.Position = 0;
            }
        }
        catch (JsonException)
        {
            // Not valid JSON — let downstream handle the error
            context.Request.Body.Position = 0;
        }

        await _next(context);
    }

    /// <summary>
    /// Recursively sanitize a JSON element, stripping HTML tags from strings.
    /// Returns null if no sanitization was needed (optimization).
    /// </summary>
    private object? SanitizeJsonElement(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => SanitizeObject(element),
            JsonValueKind.Array => SanitizeArray(element),
            JsonValueKind.String => StripHtmlTags(element.GetString() ?? ""),
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => element.GetRawText(),
        };
    }

    private Dictionary<string, object?> SanitizeObject(JsonElement element)
    {
        var result = new Dictionary<string, object?>();
        foreach (var prop in element.EnumerateObject())
        {
            // Don't sanitize password fields — they may legitimately contain special chars
            if (prop.Name.Contains("password", StringComparison.OrdinalIgnoreCase)
                || prop.Name.Contains("secret", StringComparison.OrdinalIgnoreCase)
                || prop.Name.Contains("token", StringComparison.OrdinalIgnoreCase))
            {
                result[prop.Name] = prop.Value.ValueKind == JsonValueKind.String
                    ? prop.Value.GetString()
                    : SanitizeJsonElement(prop.Value);
                continue;
            }

            result[prop.Name] = SanitizeJsonElement(prop.Value);
        }
        return result;
    }

    private List<object?> SanitizeArray(JsonElement element)
    {
        var result = new List<object?>();
        foreach (var item in element.EnumerateArray())
        {
            result.Add(SanitizeJsonElement(item));
        }
        return result;
    }

    /// <summary>
    /// Strip HTML tags from a string value.
    /// Uses regex to remove tags while preserving text content.
    /// </summary>
    private static string StripHtmlTags(string input)
    {
        if (string.IsNullOrEmpty(input))
            return input;

        // Only process if the string actually contains something that looks like HTML
        if (!input.Contains('<'))
            return input;

        return HtmlTagRegex.Replace(input, string.Empty);
    }
}

/// <summary>
/// Extension methods for Input Sanitization middleware registration.
/// </summary>
public static class InputSanitizationMiddlewareExtensions
{
    /// <summary>
    /// S0.18: Register input sanitization middleware.
    /// Strips HTML tags from JSON string values in request bodies.
    /// </summary>
    public static IApplicationBuilder UseInputSanitization(
        this IApplicationBuilder app,
        Action<InputSanitizationOptions>? configure = null
    )
    {
        var options = new InputSanitizationOptions();
        configure?.Invoke(options);
        return app.UseMiddleware<InputSanitizationMiddleware>(options);
    }
}
