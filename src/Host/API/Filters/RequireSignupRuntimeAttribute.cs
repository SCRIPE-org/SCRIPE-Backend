using System;
using System.Collections.Generic;
using System.Linq;
using Core.Application.Settings;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace API.Filters;

public sealed class RequireSignupRuntimeAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var signupSettings = context
            .HttpContext.RequestServices.GetRequiredService<IOptions<SignupSettings>>()
            .Value;

        if (!signupSettings.Enabled)
        {
            context.Result = new ObjectResult(
                new
                {
                    error = "signup_disabled",
                    message = "Self-service signup is disabled for this service.",
                }
            )
            {
                StatusCode = StatusCodes.Status503ServiceUnavailable,
            };
            return;
        }

        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME");

        // Monolith mode loads all modules in one process and is the canonical signup topology.
        if (string.IsNullOrWhiteSpace(moduleName))
        {
            return;
        }

        var configuration =
            context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var activeServices = ResolveActiveServices(moduleName, configuration);

        var hasSignupTopology =
            activeServices.Contains("Identity", StringComparer.OrdinalIgnoreCase)
            && activeServices.Contains("Entitlements", StringComparer.OrdinalIgnoreCase);

        if (hasSignupTopology)
        {
            return;
        }

        var logger = context.HttpContext.RequestServices.GetRequiredService<
            ILogger<RequireSignupRuntimeAttribute>
        >();

        logger.LogWarning(
            "Self-service signup request rejected because MODULE_NAME={ModuleName}. "
                + "Signup requires a monolith or composite server role that loads both Identity and Entitlements services.",
            moduleName
        );

        context.Result = new ObjectResult(
            new
            {
                error = "signup_topology_unsupported",
                message = "Self-service signup is unavailable in this server configuration.",
            }
        )
        {
            StatusCode = StatusCodes.Status503ServiceUnavailable,
        };
    }

    private static IReadOnlyCollection<string> ResolveActiveServices(
        string moduleName,
        IConfiguration configuration
    )
    {
        var activeServices = configuration
            .GetSection($"Architecture:ServerRoles:{moduleName}:Services")
            .GetChildren()
            .Select(s => s.Value)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Cast<string>()
            .ToList();

        if (activeServices.Count > 0)
        {
            return activeServices;
        }

        if (
            moduleName.Equals("Auth", StringComparison.OrdinalIgnoreCase)
            || moduleName.Equals("Identity", StringComparison.OrdinalIgnoreCase)
        )
        {
            return ["Identity", "Entitlements"];
        }

        return [moduleName];
    }
}
