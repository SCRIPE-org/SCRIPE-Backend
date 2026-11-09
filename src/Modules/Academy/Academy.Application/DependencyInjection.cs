using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Academy.Application.Services;

namespace Academy.Application;

/// <summary>
/// Academy Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Academy Application services.
    /// </summary>
    public static IServiceCollection AddAcademyApplication(
        this IServiceCollection services)
    {

        return services.AddScoped<TrainingSessionService>()
            .AddScoped<SessionAttendanceService>();
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
