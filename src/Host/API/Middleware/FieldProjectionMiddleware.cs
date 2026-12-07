using System.Text.Json;
using System.Text.Json.Nodes;
using API.Filters;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace API.Middleware;

/// <summary>
/// Middleware that filters response fields based on RolePermission.RestrictedFieldsJson.
/// Provides field-level security by nullifying restricted fields from JSON API responses,
/// unioning restrictions across every FLS resource resolved for the active endpoint.
/// </summary>
public partial class FieldProjectionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<FieldProjectionMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    /// <summary>
    /// Initializes a new instance of <see cref="FieldProjectionMiddleware"/>.
    /// </summary>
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
    /// Executes field-level security projection for JSON responses and guards unenforced file responses.
    /// </summary>
    public async Task InvokeAsync(HttpContext context, ICurrentUser currentUser)
    {
        // Skip if system protected admin (the only admin that is never restricted)
        if (currentUser.IsSystemProtectedAdmin)
        {
            await _next(context);
            return;
        }

        // Resolve all canonical resource identifiers ([Resource] + all [PermissionRequired] -> route fallback)
        var resources = EndpointResourceResolver.ResolveAll(context);
        var resourceLabel = resources.Count > 0 ? string.Join(",", resources) : null;

        // Merge restricted fields from:
        // 1. HttpContext.Items["RestrictedFields"] (set by authorization layer)
        // 2. ICurrentUser.RestrictedFields (from server-side cache, unioned across all endpoint resources)
        var restrictedFieldsSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (context.Items["RestrictedFields"] is HashSet<string> existingRestrictions)
        {
            foreach (var field in existingRestrictions)
            {
                restrictedFieldsSet.Add(field);
            }
        }

        foreach (var resource in resources)
        {
            if (currentUser.RestrictedFields.TryGetValue(resource, out var cachedRestrictions))
            {
                foreach (var field in cachedRestrictions)
                {
                    restrictedFieldsSet.Add(field);
                }
                _logger.LogDebug(
                    "FLS: Applying {Count} restricted fields for resource '{Resource}'",
                    cachedRestrictions.Count,
                    resource
                );
            }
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
                        // Fail closed: never copy unredacted response bytes when FLS JSON projection fails.
                        _logger.LogError(
                            ex,
                            "FLS: Failed closed due to unparseable JSON response body for resource '{Resource}'.",
                            resourceLabel ?? "unknown"
                        );

                        if (!context.Response.HasStarted)
                        {
                            context.Response.Headers.Remove("ETag");
                            context.Response.Headers.ContentLength = null;
                            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                            context.Response.ContentType = "application/json";

                            var errorBytes = JsonSerializer.SerializeToUtf8Bytes(
                                new ErrorResponse(
                                    StatusCodes.Status500InternalServerError,
                                    ErrorCodes.InternalError,
                                    "Response field security projection failed."
                                ),
                                s_jsonOptions
                            );
                            context.Response.ContentLength = errorBytes.Length;
                            await originalBodyStream.WriteAsync(errorBytes);
                        }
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
                GuardUnenforcedFileResponse(context, resourceLabel, restrictedFieldsSet.Count);

                newBodyStream.Seek(0, SeekOrigin.Begin);
                await newBodyStream.CopyToAsync(originalBodyStream);
            }
        }
        finally
        {
            context.Response.Body = originalBodyStream;
        }
    }

    // Static options — avoids per-request allocation + reflection metadata rebuild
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
}
