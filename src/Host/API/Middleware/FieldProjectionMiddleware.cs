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

    public FieldProjectionMiddleware(RequestDelegate next, ILogger<FieldProjectionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ICurrentUser currentUser)
    {
        // Skip if super admin or no restricted fields
        if (currentUser.HasRole("SUPER_ADMIN"))
        {
            await _next(context);
            return;
        }

        // Get restricted fields from header (set by authorization layer)
        var restrictedFieldsHeader = context.Items["RestrictedFields"] as HashSet<string>;
        
        if (restrictedFieldsHeader == null || restrictedFieldsHeader.Count == 0)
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
            if (context.Response.ContentType?.Contains("application/json") == true && 
                context.Response.StatusCode >= 200 && 
                context.Response.StatusCode < 300)
            {
                newBodyStream.Seek(0, SeekOrigin.Begin);
                var responseBody = await new StreamReader(newBodyStream).ReadToEndAsync();

                if (!string.IsNullOrEmpty(responseBody))
                {
                    try
                    {
                        var filteredBody = FilterRestrictedFields(responseBody, restrictedFieldsHeader);
                        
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

    private string FilterRestrictedFields(string json, HashSet<string> restrictedFields)
    {
        var node = JsonNode.Parse(json);
        if (node == null) return json;

        FilterNode(node, restrictedFields, "");
        
        return node.ToJsonString(new JsonSerializerOptions 
        { 
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
    }

    private void FilterNode(JsonNode? node, HashSet<string> restrictedFields, string path)
    {
        if (node == null) return;

        if (node is JsonObject obj)
        {
            var keysToRemove = new List<string>();
            
            foreach (var prop in obj)
            {
                var fieldPath = string.IsNullOrEmpty(path) ? prop.Key : $"{path}.{prop.Key}";
                
                // Check if this field should be restricted
                if (restrictedFields.Contains(prop.Key, StringComparer.OrdinalIgnoreCase) ||
                    restrictedFields.Contains(fieldPath, StringComparer.OrdinalIgnoreCase))
                {
                    keysToRemove.Add(prop.Key);
                }
                else
                {
                    FilterNode(prop.Value, restrictedFields, fieldPath);
                }
            }

            foreach (var key in keysToRemove)
            {
                obj.Remove(key);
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
