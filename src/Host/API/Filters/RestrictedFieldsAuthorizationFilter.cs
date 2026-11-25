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

        // Resolve all canonical resource identifiers uniformly with FieldProjectionMiddleware
        var resources = EndpointResourceResolver.ResolveAll(httpContext, context.RouteData);
        if (resources.Count == 0)
        {
            return;
        }

        var combined = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in resources)
        {
            var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                resource
            );
            foreach (var field in restrictedFields)
            {
                combined.Add(field);
            }
        }

        if (combined.Count > 0)
        {
            httpContext.Items["RestrictedFields"] = combined;
        }
    }
}
