
using Hangfire.Dashboard;

namespace API.Extensions;

/// <summary>
/// Represents the HangfireDashboardAuthorizationFilter type.
/// </summary>
public class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();

        if (httpContext.RequestServices.GetService<IWebHostEnvironment>()?.IsDevelopment() == true)
            return true;

        return httpContext.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole("SuperAdmin");
    }
}
