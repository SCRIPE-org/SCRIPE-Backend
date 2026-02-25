using System.Reflection;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Entitlements.Application;

/// <summary>
/// Entitlements Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Entitlements Application services (for MediatR assembly scanning)
    /// </summary>
    public static IServiceCollection AddEntitlementsApplication(this IServiceCollection services)
    {
        // AutoMapper profiles (v16+ API requires configuration delegate)
        services.AddAutoMapper(cfg => cfg.AddMaps(Assembly.GetExecutingAssembly()));

        // Application Services
        services.AddScoped<IEditionConstraintValidator, EditionConstraintValidator>();

        return services;
    }

    /// <summary>
    /// Get assembly for MediatR registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
