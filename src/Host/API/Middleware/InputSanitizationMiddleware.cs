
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
    /// Fields that legitimately carry HTML, scoped to the routes that accept them.
    ///
    /// A field named here passes through with its markup intact, because a downstream handler
    /// sanitizes it with an allowlist that is strictly stronger than the tag-stripping this
    /// middleware does. Every other field on the same route is still stripped.
    ///
    /// THIS LIST IS A CONTRACT. Adding an entry removes this middleware's protection from that
    /// field, so an entry is only correct when the owning handler calls
    /// <c>HtmlAllowlistSanitizer</c> (or an equally closed allowlist) on it. The three entries below
    /// map to the six call sites in SendBulkEmailCommand, SendManualEmailCommand,
    /// SendLeadEmailCommandHandler and UpdateLeadStatusCommandHandler.
    ///
    /// Scoped by route as well as by name because the field names are too generic to trust globally:
    /// "body" appears on notifications, notes and posts, none of which sanitize.
    ///
    /// Paths are matched with the API version segment removed, so an entry keyed "/api/emails/"
    /// matches "/api/v1/emails/send" and any future "/api/v2/emails/send". That differs from
    /// <see cref="ExcludedPathPrefixes"/> above, which matches the raw path and pins its version
    /// literally -- left as it was rather than quietly widening a webhook carve-out.
    /// </summary>
    public HtmlBearingRoute[] HtmlBearingRoutes { get; set; } =
    [
        // POST /api/v1/emails/send and /send-bulk -- SendManualEmailCommand.Body/SignatureHtml and
        // SendBulkEmailCommand.Body/SignatureHtml, both sanitized in their handlers.
        new("/api/emails/", ["body", "signatureHtml"]),

        // POST /api/v1/leads/{id}/send-email  -> SendLeadEmailRequest.BodyHtml
        // PUT  /api/v1/leads/{id}/status      -> UpdateLeadStatusCommand.EmailBodyOverride
        // Every other lead field (name, company, notes) is still stripped.
        new("/api/leads/", ["bodyHtml", "emailBodyOverride"]),
    ];

    /// <summary>
    /// Maximum request body size to sanitize (in bytes).
    /// Bodies larger than this are skipped (they may be file uploads).
    /// </summary>
    public long MaxBodySize { get; set; } = 1_048_576; // 1 MB
}

/// <summary>
/// One route prefix plus the field names on it that carry HTML by design.
/// See <see cref="InputSanitizationOptions.HtmlBearingRoutes"/> for the contract this implies.
/// </summary>
/// <param name="PathPrefix">Version-stripped path prefix, e.g. "/api/emails/".</param>
/// <param name="FieldNames">JSON property names, matched exactly and case-insensitively.</param>
public sealed record HtmlBearingRoute(string PathPrefix, string[] FieldNames);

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

    // "/api/v1/", "/api/v2.1/" -> "/api/", so HtmlBearingRoutes entries need no version literal.
    private static readonly System.Text.RegularExpressions.Regex ApiVersionSegment =
        new(@"^/api/v[0-9]+(\.[0-9]+)?/", System.Text.RegularExpressions.RegexOptions.Compiled
            | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static readonly string[] CredentialFieldSuffixes = ["password", "secret", "token"];

    private static readonly IReadOnlySet<string> EmptyFieldSet =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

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
            var htmlBearingFields = HtmlBearingFieldsFor(path);
            var sanitizedJson = SanitizeJsonElement(doc.RootElement, htmlBearingFields);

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
    private object? SanitizeJsonElement(JsonElement element, IReadOnlySet<string> htmlBearingFields)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => SanitizeObject(element, htmlBearingFields),
            JsonValueKind.Array => SanitizeArray(element, htmlBearingFields),
            JsonValueKind.String => StripHtmlTags(element.GetString() ?? ""),
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => element.GetRawText(),
        };
    }

    private Dictionary<string, object?> SanitizeObject(
        JsonElement element, IReadOnlySet<string> htmlBearingFields)
    {
        var result = new Dictionary<string, object?>();
        foreach (var prop in element.EnumerateObject())
        {
            // A credential must not be rewritten -- stripping <...> from a password corrupts it and
            // the user is told their credentials are wrong. See IsCredentialField for why the rule
            // is a suffix match rather than the substring match it used to be.
            //
            // A field that carries HTML by design is passed through for the same reason -- an
            // allowlist sanitizer downstream owns it. See InputSanitizationOptions.HtmlBearingRoutes.
            if (IsCredentialField(prop.Name) || htmlBearingFields.Contains(prop.Name))
            {
                result[prop.Name] = prop.Value.ValueKind == JsonValueKind.String
                    ? prop.Value.GetString()
                    : SanitizeJsonElement(prop.Value, htmlBearingFields);
                continue;
            }

            result[prop.Name] = SanitizeJsonElement(prop.Value, htmlBearingFields);
        }
        return result;
    }

    private List<object?> SanitizeArray(JsonElement element, IReadOnlySet<string> htmlBearingFields)
    {
        var result = new List<object?>();
        foreach (var item in element.EnumerateArray())
        {
            result.Add(SanitizeJsonElement(item, htmlBearingFields));
        }
        return result;
    }

    /// <summary>
    /// True for a field whose value must reach the handler byte-for-byte because it is a credential.
    ///
    /// <para>
    /// The name must EQUAL or END WITH one of the three terms, not merely contain it. The previous
    /// substring rule opted far more out of sanitization than it meant to: a field called
    /// <c>tokenHint</c>, <c>secretQuestion</c> or <c>passwordPolicyDescription</c> carried its script
    /// tag straight through, purely because of what it was named.
    /// </para>
    ///
    /// <para>
    /// A suffix rule was chosen over a hand-enumerated list of names. The codebase has more than
    /// fifty properties whose names contain these terms, and an incomplete allowlist would start
    /// corrupting a real credential -- which surfaces as users being unable to log in, not as a
    /// failing test. The suffix rule needs no enumeration and cannot go stale as DTOs are added.
    /// </para>
    ///
    /// <para>
    /// Where the narrower rule now sanitizes something it previously skipped -- <c>passwordHash</c>,
    /// <c>tokenId</c>, <c>secretKey</c>, <c>setupTokenHash</c> -- the values are hashes, GUIDs or
    /// base64/alphanumeric keys, so tag-stripping is a no-op on them. Nothing in that set can contain
    /// a "&lt;...&gt;" sequence and still be valid.
    /// </para>
    /// </summary>
    private static bool IsCredentialField(string name)
    {
        foreach (var term in CredentialFieldSuffixes)
        {
            if (name.Equals(term, StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(term, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Resolves the HTML-bearing field names for a request path, with the API version segment
    /// removed so a future /api/v2/... route is covered without a second entry.
    /// </summary>
    private IReadOnlySet<string> HtmlBearingFieldsFor(string path)
    {
        var normalised = ApiVersionSegment.Replace(path, "/api/");

        foreach (var route in _options.HtmlBearingRoutes)
        {
            if (normalised.StartsWith(route.PathPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return route.FieldNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
            }
        }

        return EmptyFieldSet;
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
