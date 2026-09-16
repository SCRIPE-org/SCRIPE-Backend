
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;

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
        var resource = httpContext
            .GetEndpoint()
            ?.Metadata.OfType<ResourceAttribute>()
            .FirstOrDefault()
            ?.ResourceName;

        if (string.IsNullOrEmpty(resource))
        {
            // Try to infer from controller name
            resource = context.RouteData.Values["controller"]?.ToString()?.ToLowerInvariant();
        }

        if (!string.IsNullOrEmpty(resource))
        {
            var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                resource
            );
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
