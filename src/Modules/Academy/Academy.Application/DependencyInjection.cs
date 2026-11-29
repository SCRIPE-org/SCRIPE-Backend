using System.Reflection;
using Academy.Application.DataExchange;
using Academy.Application.Security;
using Academy.Application.Services;
using Core.Application.Security;
using Microsoft.Extensions.DependencyInjection;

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
        services.AddScoped<AcademyYouthSafeguardingFieldEvaluator>();
        services.AddScoped<IContextualFieldRestrictionEvaluator>(sp =>
            sp.GetRequiredService<AcademyYouthSafeguardingFieldEvaluator>());

        services.AddAcademySearchAndDataExchange();

        return services.AddScoped<TrainingSessionService>()
            .AddScoped<SessionAttendanceService>();
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
