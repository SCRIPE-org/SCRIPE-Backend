using System.Reflection;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.Configuration;

namespace API.Services;

/// <summary>Describes an API-key-callable v1 endpoint unlocked by a key's granted scopes.</summary>
public sealed record ApiKeyUnlockedEndpointDto(
    string Method,
    string Path,
    string Module,
    string? RequiredScope,
    string Summary
);

/// <summary>Concise HTTP status reference returned alongside endpoint discovery.</summary>
public sealed record ApiKeyErrorReferenceDto(int Status, string Code, string Meaning);

/// <summary>Response contract for <c>GET /api/v1/integrations/apikeys/{id}/endpoints</c>.</summary>
public sealed record ApiKeyUnlockedEndpointsResponse(
    string CanonicalApiBaseUrl,
    string WhoamiPath,
    string OpenApiSpecPath,
    bool IsScopesRestricted,
    int TotalUnlockedCount,
    IReadOnlyList<ApiKeyUnlockedEndpointDto> Endpoints,
    IReadOnlyList<ApiKeyErrorReferenceDto> ErrorReference
);

/// <summary>Resolves canonical public API base URLs safely (origin only, no userinfo/query/fragment).</summary>
public static class ApiKeyPublicBaseUrlHelper
{
    /// <summary>Relative path of the universal X-API-Key identity verification endpoint.</summary>
    public const string WhoamiPath = "/api/v1/integrations/connect/whoami";

    /// <summary>Relative path of the v1 OpenAPI JSON document.</summary>
    public const string OpenApiSpecPath = "/swagger/v1/swagger.json";

    /// <summary>Reads strict <c>https://</c> <c>ApiKeys:PublicBaseUrl</c>, falling back to request origin.</summary>
    public static string Resolve(IConfiguration? configuration, HttpRequest? request)
    {
        var configured = configuration?["ApiKeys:PublicBaseUrl"];
        if (
            !string.IsNullOrWhiteSpace(configured)
            && Uri.TryCreate(configured.Trim(), UriKind.Absolute, out var uri)
            && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(uri.Host)
        )
        {
            return uri.IsDefaultPort
                ? $"https://{uri.Host.ToLowerInvariant()}"
                : $"https://{uri.Host.ToLowerInvariant()}:{uri.Port}";
        }

        if (request is not null && request.Host.HasValue)
        {
            var scheme = string.Equals(request.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                ? Uri.UriSchemeHttp
                : Uri.UriSchemeHttps;
            return $"{scheme}://{request.Host.Value}";
        }

        return "https://localhost";
    }
}

/// <summary>Discovers real ASP.NET Core v1 endpoints callable with a key's granted scopes.</summary>
public interface IApiKeyEndpointDiscoveryService
{
    /// <summary>Returns the FLS-suppressed envelope when the caller may not read <c>scopes</c>.</summary>
    ApiKeyUnlockedEndpointsResponse BuildRestrictedResponse(string canonicalApiBaseUrl);

    /// <summary>Introspects v1 endpoints, excluding human-only/anonymous routes and matching scopes.</summary>
    ApiKeyUnlockedEndpointsResponse DiscoverUnlockedEndpoints(
        IReadOnlyCollection<string> grantedScopes,
        string canonicalApiBaseUrl
    );
}

/// <summary>Default <see cref="IApiKeyEndpointDiscoveryService"/> backed by <see cref="IApiDescriptionGroupCollectionProvider"/>.</summary>
public sealed class ApiKeyEndpointDiscoveryService(
    IApiDescriptionGroupCollectionProvider apiDescriptions
) : IApiKeyEndpointDiscoveryService
{
    private static readonly IReadOnlyList<ApiKeyErrorReferenceDto> StandardErrors =
    [
        new(401, "ApiKey.Unauthorized", "Missing, invalid, expired, or revoked X-API-Key header."),
        new(403, "ApiKey.EnvironmentOrScopeForbidden", "Key environment mismatch or missing required scope."),
        new(429, "RateLimit.Exceeded", "Per-minute rate limit or monthly quota exceeded; inspect Retry-After."),
        new(503, "Service.Unavailable", "Transient backend unavailability; retry with bounded backoff."),
    ];

    private static readonly ApiKeyUnlockedEndpointDto WhoamiEndpoint = new(
        "GET",
        ApiKeyPublicBaseUrlHelper.WhoamiPath,
        "Integrations",
        null,
        "Verify active X-API-Key identity, environment, scopes, and quota."
    );

    /// <inheritdoc />
    public ApiKeyUnlockedEndpointsResponse BuildRestrictedResponse(string canonicalApiBaseUrl) =>
        new(
            canonicalApiBaseUrl,
            ApiKeyPublicBaseUrlHelper.WhoamiPath,
            ApiKeyPublicBaseUrlHelper.OpenApiSpecPath,
            IsScopesRestricted: true,
            TotalUnlockedCount: 0,
            Endpoints: [],
            ErrorReference: StandardErrors
        );

    /// <inheritdoc />
    public ApiKeyUnlockedEndpointsResponse DiscoverUnlockedEndpoints(
        IReadOnlyCollection<string> grantedScopes,
        string canonicalApiBaseUrl
    )
    {
        var scopeSet = new HashSet<string>(
            grantedScopes.Where(static s => !string.IsNullOrWhiteSpace(s)),
            StringComparer.OrdinalIgnoreCase
        );
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            $"GET {ApiKeyPublicBaseUrlHelper.WhoamiPath}",
        };
        var results = new List<ApiKeyUnlockedEndpointDto> { WhoamiEndpoint };

        foreach (var group in apiDescriptions.ApiDescriptionGroups.Items)
        {
            if (
                !string.IsNullOrWhiteSpace(group.GroupName)
                && !string.Equals(group.GroupName, "v1", StringComparison.OrdinalIgnoreCase)
            )
            {
                continue;
            }

            foreach (var description in group.Items)
            {
                if (description.ActionDescriptor is not ControllerActionDescriptor action)
                    continue;

                var path = NormalizePath(description.RelativePath);
                if (!path.StartsWith("/api/v1/", StringComparison.OrdinalIgnoreCase))
                    continue;

                var method = (description.HttpMethod ?? "GET").ToUpperInvariant();
                if (!seen.Add($"{method} {path}") || IsExcludedFromApiKeys(action))
                    continue;

                var required = GetRequiredPermissions(action);
                if (required.Count == 0 || !required.All(scopeSet.Contains))
                    continue;

                var module = ResolveModuleName(action, path);
                results.Add(
                    new ApiKeyUnlockedEndpointDto(
                        method,
                        path,
                        module,
                        required[0],
                        $"{method} {HumanizeActionName(action.ActionName)} ({module})"
                    )
                );
            }
        }

        var ordered = results
            .OrderByDescending(static e => e.Path == ApiKeyPublicBaseUrlHelper.WhoamiPath)
            .ThenBy(static e => e.Module, StringComparer.OrdinalIgnoreCase)
            .ThenBy(static e => e.Path, StringComparer.OrdinalIgnoreCase)
            .ThenBy(static e => e.Method, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ApiKeyUnlockedEndpointsResponse(
            canonicalApiBaseUrl,
            ApiKeyPublicBaseUrlHelper.WhoamiPath,
            ApiKeyPublicBaseUrlHelper.OpenApiSpecPath,
            IsScopesRestricted: false,
            ordered.Count,
            ordered,
            StandardErrors
        );
    }

    private static readonly HashSet<string> ExcludedAuthPolicies = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "PlatformUserPolicy",
        "OperationalUserOnly",
        "CustomerAccountOnly",
        "PluginTokenOnly",
    };

    private static bool IsExcludedFromApiKeys(ControllerActionDescriptor action) =>
        HasAttribute<OperationalUserOnlyAttribute>(action)
        || HasAttribute<PlatformUserOnlyAttribute>(action)
        || HasAttribute<CustomerAccountOnlyAttribute>(action)
        || HasAttribute<PluginTokenOnlyAttribute>(action)
        || HasAttribute<InternalServiceOnlyAttribute>(action)
        || HasAttribute<AllowAnonymousAttribute>(action)
        || HasExcludedAuthorizePolicy(action);

    private static bool HasExcludedAuthorizePolicy(ControllerActionDescriptor action) =>
        action
            .EndpointMetadata.OfType<AuthorizeAttribute>()
            .Concat(action.MethodInfo.GetCustomAttributes<AuthorizeAttribute>(true))
            .Concat(action.ControllerTypeInfo.GetCustomAttributes<AuthorizeAttribute>(true))
            .Any(static a =>
                (!string.IsNullOrWhiteSpace(a.Policy) && ExcludedAuthPolicies.Contains(a.Policy))
                || !string.IsNullOrWhiteSpace(a.Roles)
            );

    private static bool HasAttribute<TAttribute>(ControllerActionDescriptor action)
        where TAttribute : Attribute =>
        action.EndpointMetadata.OfType<TAttribute>().Any()
        || action.MethodInfo.GetCustomAttribute<TAttribute>(inherit: true) is not null
        || action.ControllerTypeInfo.GetCustomAttribute<TAttribute>(inherit: true) is not null;

    private static List<string> GetRequiredPermissions(ControllerActionDescriptor action) =>
        action.EndpointMetadata.OfType<PermissionRequiredAttribute>().Select(static a => a.Permission)
            .Concat(action.MethodInfo.GetCustomAttributes<PermissionRequiredAttribute>(true).Select(static a => a.Permission))
            .Concat(action.ControllerTypeInfo.GetCustomAttributes<PermissionRequiredAttribute>(true).Select(static a => a.Permission))
            .Where(static p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string ResolveModuleName(ControllerActionDescriptor action, string path)
    {
        var attr =
            action.EndpointMetadata.OfType<BelongsToModuleAttribute>().FirstOrDefault()
            ?? action.ControllerTypeInfo.GetCustomAttribute<BelongsToModuleAttribute>(true);
        if (!string.IsNullOrWhiteSpace(attr?.ModuleName))
            return attr.ModuleName;

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= 3 ? segments[2] : "Platform";
    }

    private static string NormalizePath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return "/";

        return "/" + relativePath.Replace("v{version:apiVersion}", "v1", StringComparison.OrdinalIgnoreCase).Trim('/');
    }

    private static string HumanizeActionName(string actionName)
    {
        if (string.IsNullOrWhiteSpace(actionName))
            return "operation";

        var trimmed = actionName.EndsWith("Async", StringComparison.Ordinal) ? actionName[..^5] : actionName;
        var chars = new List<char>(trimmed.Length + 6);
        for (var i = 0; i < trimmed.Length; i++)
        {
            var c = trimmed[i];
            if (i > 0 && char.IsUpper(c) && char.IsLower(trimmed[i - 1]))
                chars.Add(' ');
            chars.Add(c);
        }

        return new string(chars.ToArray()).Trim();
    }
}
