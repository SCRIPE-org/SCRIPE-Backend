using Core.Application.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Text.Json;

namespace API.Filters;

/// <summary>
/// Authorization filter that extracts RestrictedFieldsJson from user permissions
/// and populates HttpContext.Items for use by FieldProjectionMiddleware.
/// 
/// This filter should run after authentication and before action execution.
/// </summary>
public class RestrictedFieldsAuthorizationFilter : IAsyncAuthorizationFilter
{
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public RestrictedFieldsAuthorizationFilter(IRestrictedFieldsResolver restrictedFieldsResolver)
    {
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var httpContext = context.HttpContext;
        
        // Get the endpoint's resource (from route or attribute)
        var resource = httpContext.GetEndpoint()?.Metadata
            .OfType<ResourceAttribute>()
            .FirstOrDefault()?.ResourceName;

        if (string.IsNullOrEmpty(resource))
        {
            // Try to infer from controller name
            resource = context.RouteData.Values["controller"]?.ToString()?.ToLowerInvariant();
        }

        if (!string.IsNullOrEmpty(resource))
        {
            var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(resource);
            if (restrictedFields.Count > 0)
            {
                httpContext.Items["RestrictedFields"] = restrictedFields;
            }
        }
    }
}

/// <summary>
/// Attribute to specify the resource name for restricted fields resolution.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class ResourceAttribute : Attribute
{
    public string ResourceName { get; }

    public ResourceAttribute(string resourceName)
    {
        ResourceName = resourceName;
    }
}

/// <summary>
/// Interface for resolving restricted fields based on user's role permissions.
/// </summary>
public interface IRestrictedFieldsResolver
{
    Task<HashSet<string>> GetRestrictedFieldsAsync(string resource, CancellationToken ct = default);
}

/// <summary>
/// Implementation that extracts restricted fields from current user's claims.
/// </summary>
public class RestrictedFieldsResolver : IRestrictedFieldsResolver
{
    private readonly ICurrentUser _currentUser;

    public RestrictedFieldsResolver(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
    }

    public Task<HashSet<string>> GetRestrictedFieldsAsync(string resource, CancellationToken ct = default)
    {
        var restrictedFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Super admin has no restrictions
        if (_currentUser.HasRole("SUPER_ADMIN"))
        {
            return Task.FromResult(restrictedFields);
        }

        // Get restricted fields from claims (populated at login from RolePermission.RestrictedFieldsJson)
        var restrictedFieldsClaim = _currentUser.GetClaim("restricted_fields");
        if (!string.IsNullOrEmpty(restrictedFieldsClaim))
        {
            try
            {
                var allRestrictions = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(restrictedFieldsClaim);
                if (allRestrictions != null && allRestrictions.TryGetValue(resource, out var fields))
                {
                    foreach (var field in fields)
                    {
                        restrictedFields.Add(field);
                    }
                }
            }
            catch (JsonException)
            {
                // Invalid JSON, ignore
            }
        }

        return Task.FromResult(restrictedFields);
    }
}
