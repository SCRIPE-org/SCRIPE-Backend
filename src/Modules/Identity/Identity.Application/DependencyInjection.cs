using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Application;

/// <summary>
/// Identity Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Identity Application services (for MediatR assembly scanning)
    /// </summary>
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
    {
        // AutoMapper profiles (v16+ API requires configuration delegate)
        services.AddAutoMapper(cfg => cfg.AddMaps(Assembly.GetExecutingAssembly()));

        return services;
    }

    /// <summary>
    /// Get assembly for MediatR registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
