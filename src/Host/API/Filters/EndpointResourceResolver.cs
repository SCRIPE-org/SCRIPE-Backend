using Core.Application.Abstractions;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace API.Filters;

/// <summary>
/// Resolves the canonical field-level security (FLS) resource identifier(s) for the active HTTP request
/// across both JSON projection (<see cref="API.Middleware.FieldProjectionMiddleware"/>) and authorization
/// filter extraction (<see cref="RestrictedFieldsAuthorizationFilter"/>).
/// Precedence: explicit <see cref="ResourceAttribute"/> metadata (action overrides class),
/// distinct resources derived from all <see cref="PermissionRequiredAttribute"/> metadata,
/// then MVC controller / URL route fallback.
/// </summary>
public static class EndpointResourceResolver
{
    /// <summary>
    /// Resolves the primary lowercase FLS resource identifier for <paramref name="context"/>,
    /// or <see langword="null"/> if none can be inferred.
    /// </summary>
    public static string? Resolve(HttpContext context, RouteData? routeData = null)
    {
        var resources = ResolveAll(context, routeData);
        return resources.Count > 0 ? resources[0] : null;
    }

    /// <summary>
    /// Resolves all distinct lowercase FLS resource identifiers applicable to <paramref name="context"/>
    /// so endpoints guarded by multiple <see cref="PermissionRequiredAttribute"/> resources union
    /// every restricted field set instead of silently dropping field-level security.
    /// </summary>
    public static IReadOnlyList<string> ResolveAll(HttpContext context, RouteData? routeData = null)
    {
        ArgumentNullException.ThrowIfNull(context);

        var results = new List<string>(2);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfNew(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return;
            }

            var normalized = candidate.Trim().ToLowerInvariant();
            if (seen.Add(normalized))
            {
                results.Add(normalized);
            }
        }

        var endpoint = context.GetEndpoint();
        var explicitResource = endpoint
            ?.Metadata.GetOrderedMetadata<ResourceAttribute>()
            .LastOrDefault()
            ?.ResourceName;
        AddIfNew(explicitResource);

        var permissionAttrs = endpoint?.Metadata.GetOrderedMetadata<PermissionRequiredAttribute>();
        if (permissionAttrs is { Count: > 0 })
        {
            foreach (var attr in permissionAttrs)
            {
                AddIfNew(PermissionResourceNormalizer.ExtractResource(attr.Permission));
            }
        }

        if (results.Count > 0)
        {
            return results;
        }

        var controllerName = (
            routeData?.Values["controller"] ?? context.GetRouteValue("controller")
        )?.ToString();
        if (!string.IsNullOrWhiteSpace(controllerName))
        {
            AddIfNew(controllerName);
            return results;
        }

        AddIfNew(ExtractResourceSegmentFromPath(context.Request.Path.Value));
        return results;
    }

    private static string? ExtractResourceSegmentFromPath(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < segments.Length; i++)
        {
            if (
                segments[i].Equals("api", StringComparison.OrdinalIgnoreCase)
                && i + 2 < segments.Length
            )
            {
                return segments[i + 2].ToLowerInvariant();
            }
        }

        return segments.Length > 0 ? segments[0].ToLowerInvariant() : null;
    }
}
