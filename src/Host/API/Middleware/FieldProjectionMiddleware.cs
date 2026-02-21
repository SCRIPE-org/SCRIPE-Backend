using System.Text.Json;
using System.Text.Json.Nodes;
using Core.Application.Abstractions;

namespace API.Middleware;

/// <summary>
/// Middleware that filters response fields based on RolePermission.RestrictedFieldsJson.
/// This provides field-level security by removing sensitive fields from API responses.
/// </summary>
public class FieldProjectionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<FieldProjectionMiddleware> _logger;

    public FieldProjectionMiddleware(
        RequestDelegate next,
        ILogger<FieldProjectionMiddleware> logger
    )
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ICurrentUser currentUser)
    {
        // Skip if system super admin (the only role that is never restricted)
        if (currentUser.HasRole("SYSTEM_SUPER_ADMIN"))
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
