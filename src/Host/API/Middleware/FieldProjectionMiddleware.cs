using System.Text.Json;
using System.Text.Json.Nodes;
using API.Filters;
using Core.Application.Abstractions;
using Core.Application.DataExchange;

namespace API.Middleware;

/// <summary>
/// Middleware that filters response fields based on RolePermission.RestrictedFieldsJson.
/// This provides field-level security by removing sensitive fields from API responses.
/// </summary>
public class FieldProjectionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<FieldProjectionMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public FieldProjectionMiddleware(
        RequestDelegate next,
        ILogger<FieldProjectionMiddleware> logger,
        IHostEnvironment environment
    )
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    /// <summary>
    /// Route prefixes that return a FILE and are known NOT to apply field-level security — finding
    /// F-4. This is a frozen inventory of existing debt, not a permission list.
    ///
    /// <para>
    /// <b>Why an allowlist and not a fix.</b> This middleware enforces FLS by parsing the response
    /// body as JSON and removing keys. It is structurally incapable of doing that to an XLSX, a PDF or
    /// a byte stream — you cannot delete a column from a spreadsheet by editing text. So the
    /// content-type gate below is not an oversight to be widened; the enforcement for a file response
    /// has to happen in the handler that builds it, before serialization.
    /// </para>
    ///
    /// <para>
    /// Until every entry here does that, the gap is real. What this list changes is that the gap is
    /// now <b>inventoried and frozen</b>: a NEW file-returning endpoint that does not self-enforce
    /// throws outside Production instead of silently joining the list. Existing debt is visible;
    /// new debt is impossible.
    /// </para>
    ///
    /// <para>
    /// To remove an entry: make its handler consult the restricted-field set itself (see
    /// <c>GetEntityCustomFieldValuesQueryHandler</c> for the shape) and delete the line. Do not add
    /// an entry to silence a failure.
    /// </para>
    /// </summary>
    private static readonly string[] FileResponseEndpointsWithoutFieldSecurity =
    [
        "/compliance/dsr", // DSR export bundle — subject-scoped by construction
        "/compliance/reports", // regulator report PDFs
        "/analytics", // analytics export + report PDF
        "/invoices", // invoice PDFs
        "/subscriptions", // subscription + commission exports
        "/downloads", // media file streaming
    ];

    public async Task InvokeAsync(HttpContext context, ICurrentUser currentUser)
    {
        // Skip if system protected admin (the only admin that is never restricted)
        if (currentUser.IsSystemProtectedAdmin)
        {
            await _next(context);
            return;
        }

        // Get resource name from route (e.g., /api/admins -> "admins")
        var resource = GetResourceFromRoute(context);

        // Merge restricted fields from:
        // 1. HttpContext.Items["RestrictedFields"] (set by authorization layer)
        // 2. ICurrentUser.RestrictedFields (from server-side cache, keyed by resource)
        var restrictedFieldsSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Source 1: HttpContext.Items (legacy/authorization layer)
        if (context.Items["RestrictedFields"] is HashSet<string> existingRestrictions)
        {
            foreach (var field in existingRestrictions)
            {
                restrictedFieldsSet.Add(field);
            }
        }

        // Source 2: Server-side cache (ICurrentUser.RestrictedFields)
        if (
            !string.IsNullOrEmpty(resource)
            && currentUser.RestrictedFields.TryGetValue(resource, out var jwtRestrictions)
        )
        {
            foreach (var field in jwtRestrictions)
            {
                restrictedFieldsSet.Add(field);
            }
            _logger.LogDebug(
                "FLS: Applying {Count} restricted fields for resource '{Resource}'",
                jwtRestrictions.Count,
                resource
            );
        }

        if (restrictedFieldsSet.Count == 0)
        {
            await _next(context);
            return;
        }

        // Capture the response body
        var originalBodyStream = context.Response.Body;
        using var newBodyStream = new MemoryStream();
        context.Response.Body = newBodyStream;

        try
        {
            await _next(context);

            // Only process JSON responses
            if (
                context.Response.ContentType?.Contains("application/json") == true
                && context.Response.StatusCode >= 200
                && context.Response.StatusCode < 300
            )
            {
                newBodyStream.Seek(0, SeekOrigin.Begin);
                var responseBody = await new StreamReader(newBodyStream).ReadToEndAsync();

                if (!string.IsNullOrEmpty(responseBody))
                {
                    try
                    {
                        var filteredBody = FilterRestrictedFields(
                            responseBody,
                            restrictedFieldsSet
                        );

                        var bytes = System.Text.Encoding.UTF8.GetBytes(filteredBody);
                        context.Response.ContentLength = bytes.Length;

                        await originalBodyStream.WriteAsync(bytes);
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogWarning(ex, "Failed to parse response body for field filtering");
                        newBodyStream.Seek(0, SeekOrigin.Begin);
                        await newBodyStream.CopyToAsync(originalBodyStream);
                    }
                }
                else
                {
                    newBodyStream.Seek(0, SeekOrigin.Begin);
                    await newBodyStream.CopyToAsync(originalBodyStream);
                }
            }
            else
            {
                // A non-JSON response reached a caller who HAS restricted fields, so nothing above
                // enforced them. See FileResponseEndpointsWithoutFieldSecurity for why this cannot be
                // fixed here and must be fixed in the handler.
                GuardUnenforcedFileResponse(context, resource, restrictedFieldsSet.Count);

                newBodyStream.Seek(0, SeekOrigin.Begin);
                await newBodyStream.CopyToAsync(originalBodyStream);
            }
        }
        finally
        {
            context.Response.Body = originalBodyStream;
        }
    }

    // P1.1: Static options — avoids per-request allocation + reflection metadata rebuild
    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private string FilterRestrictedFields(string json, HashSet<string> restrictedFields)
    {
        var node = JsonNode.Parse(json);
        if (node == null)
            return json;

        FilterNode(node, restrictedFields, "");

        return node.ToJsonString(s_jsonOptions);
    }

    private void FilterNode(JsonNode? node, HashSet<string> restrictedFields, string path)
    {
        if (node == null)
            return;

        if (node is JsonObject obj)
        {
            var keysToNullify = new List<string>();

            foreach (var prop in obj)
            {
                var fieldPath = string.IsNullOrEmpty(path) ? prop.Key : $"{path}.{prop.Key}";

                // Check if this field should be restricted
                if (
                    restrictedFields.Contains(prop.Key, StringComparer.OrdinalIgnoreCase)
                    || restrictedFields.Contains(fieldPath, StringComparer.OrdinalIgnoreCase)
                )
                {
                    keysToNullify.Add(prop.Key);
                }
                else
                {
                    FilterNode(prop.Value, restrictedFields, fieldPath);
                }
            }

            foreach (var key in keysToNullify)
            {
                obj[key] = null;
            }
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
            {
                FilterNode(item, restrictedFields, path);
            }
        }
    }

    /// <summary>
    /// Extracts resource name from route path.
    /// E.g., /api/v1/admins -> "admins", /api/v1/admins/123 -> "admins"
    /// Routes use versioning: /api/v{N}/[controller]
    /// </summary>
    private static string? GetResourceFromRoute(HttpContext context)
    {
        var endpointResource = context
            .GetEndpoint()
            ?.Metadata.GetMetadata<ResourceAttribute>()
            ?.ResourceName;
        if (!string.IsNullOrWhiteSpace(endpointResource))
            return endpointResource.ToLowerInvariant();

        var path = context.Request.Path.Value;
        if (string.IsNullOrEmpty(path))
            return null;

        // Split path and find the resource segment (typically after /api/v1/)
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Look for resource segment after "api" + version (e.g., /api/v1/admins)
        for (int i = 0; i < segments.Length; i++)
        {
            if (
                segments[i].Equals("api", StringComparison.OrdinalIgnoreCase)
                && i + 2 < segments.Length
            )
            {
                // Skip version segment (e.g., "v1") to get the actual resource
                return segments[i + 2].ToLowerInvariant();
            }
        }

        // Fallback: return first segment
        return segments.Length > 0 ? segments[0].ToLowerInvariant() : null;
    }

    /// <summary>
    /// Turns a silent field-level-security bypass on a file response into a loud one.
    ///
    /// <para>
    /// Outside Production this THROWS, so a new file-returning endpoint cannot ship without either
    /// self-enforcing or being added to the frozen inventory deliberately. In Production it logs an
    /// error instead: breaking an existing export at runtime would be a worse outcome than the gap it
    /// is reporting, and the inventory means every Production path here is already known.
    /// </para>
    ///
    /// <para>
    /// Only fires when the caller actually HAS restricted fields and the response actually succeeded.
    /// A caller with no restrictions has nothing to enforce, and a 4xx/5xx body is not data.
    /// </para>
    /// </summary>
    private void GuardUnenforcedFileResponse(
        HttpContext context,
        string? resource,
        int restrictedFieldCount
    )
    {
        if (
            restrictedFieldCount == 0
            || context.Response.StatusCode < 200
            || context.Response.StatusCode >= 300
        )
        {
            return;
        }

        var contentType = context.Response.ContentType ?? string.Empty;

        // A JSON response was handled above. An empty content type is a body-less response
        // (204/304), which carries no fields to strip.
        if (contentType.Length == 0 || contentType.Contains("application/json"))
        {
            return;
        }

        // DataTransfer and other streaming handlers that explicitly enforce IRestrictedFieldsResolver
        // + ICustomFieldRestrictionResolver on cell output set this per-request flag.
        if (
            context.Items.TryGetValue(FieldLevelSecurityKeys.SelfEnforced, out var selfEnforced)
            && selfEnforced is true
        )
        {
            return;
        }

        var path = context.Request.Path.Value ?? string.Empty;
        var inventoried = FileResponseEndpointsWithoutFieldSecurity.Any(prefix =>
            MatchesInventoryPrefix(path, prefix)
        );

        if (inventoried)
        {
            _logger.LogWarning(
                "FLS: '{Path}' returned {ContentType} to a caller with {Count} restricted field(s) on "
                    + "resource '{Resource}'. This endpoint is in the known-unenforced inventory (finding "
                    + "F-4) -- field-level security must be applied in its handler.",
                path,
                contentType,
                restrictedFieldCount,
                resource
            );
            return;
        }

        var message =
            $"Field-level security was not applied: '{path}' returned '{contentType}' to a caller with "
            + $"{restrictedFieldCount} restricted field(s) on resource '{resource}'. This middleware "
            + "enforces FLS by rewriting a JSON body and cannot do so for a file response. Apply the "
            + "restricted-field set inside the handler that builds this response (see "
            + "GetEntityCustomFieldValuesQueryHandler), or -- only if the response provably contains "
            + "no restrictable field -- add its route prefix to "
            + "FieldProjectionMiddleware.FileResponseEndpointsWithoutFieldSecurity with a reason.";

        if (_environment.IsProduction())
        {
            // Logged, not thrown: breaking a live export is a worse outcome than reporting the gap,
            // and every Production path that reaches here is in the inventory above by construction.
            _logger.LogError("FLS: {Message}", message);
            return;
        }

        throw new InvalidOperationException(message);
    }

    private static bool MatchesInventoryPrefix(string path, string prefix)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(prefix))
            return false;

        var normalized = StripApiVersionPrefix(path);
        return normalized.Equals(prefix, StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase);
    }

    private static string StripApiVersionPrefix(string path)
    {
        var trimmed = path.Trim();
        if (!trimmed.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        var afterApi = trimmed["/api".Length..];
        // Strip optional /v{number...} segment (e.g., /v1, /v1.0, /v2)
        if (
            afterApi.Length >= 3
            && (afterApi[1] == 'v' || afterApi[1] == 'V')
            && char.IsDigit(afterApi[2])
        )
        {
            var nextSlash = afterApi.IndexOf('/', 1);
            return nextSlash >= 0 ? afterApi[nextSlash..] : "/";
        }

        return afterApi;
    }
}

/// <summary>
/// Extension methods for registering the FieldProjectionMiddleware.
/// </summary>
public static class FieldProjectionMiddlewareExtensions
{
    public static IApplicationBuilder UseFieldProjection(this IApplicationBuilder app)
    {
        return app.UseMiddleware<FieldProjectionMiddleware>();
    }
}
