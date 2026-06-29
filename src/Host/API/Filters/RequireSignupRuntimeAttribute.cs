using System;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Core.Application.Settings;

namespace API.Filters;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireSignupRuntimeAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var signupSettings = context.HttpContext.RequestServices
            .GetRequiredService<IOptions<SignupSettings>>()
            .Value;

        if (!signupSettings.Enabled)
        {
            context.Result = new ObjectResult(new
            {
                error = "signup_disabled",
                message = "Self-service signup is disabled for this service."
            })
            {
                StatusCode = StatusCodes.Status503ServiceUnavailable
            };
            return;
        }

        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME");
        if (string.IsNullOrWhiteSpace(moduleName) ||
            moduleName.Equals("Gateway", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();

        // Find which services the current server role is loading
        var activeServices = configuration
            .GetSection($"Architecture:ServerRoles:{moduleName}:Services")
            .GetChildren()
            .Select(s => s.Value!)
            .ToList();

        // Fallback: If not configured, and it's Auth or Identity, default to loading Entitlements
        var hasEntitlements = activeServices.Count == 0
            ? moduleName.Equals("Auth", StringComparison.OrdinalIgnoreCase) || moduleName.Equals("Identity", StringComparison.OrdinalIgnoreCase)
            : activeServices.Contains("Entitlements", StringComparer.OrdinalIgnoreCase);

        if (hasEntitlements)
        {
            return;
        }

        var logger = context.HttpContext.RequestServices
            .GetRequiredService<ILogger<RequireSignupRuntimeAttribute>>();

        logger.LogWarning(
            "Self-service signup request rejected because MODULE_NAME={ModuleName}. " +
            "This role does not register Entitlements services.",
            moduleName);

        context.Result = new ObjectResult(new
        {
            error = "signup_topology_unsupported",
            message = "Self-service signup is unavailable in this server configuration."
        })
        {
            StatusCode = StatusCodes.Status503ServiceUnavailable
        };
    }
}
