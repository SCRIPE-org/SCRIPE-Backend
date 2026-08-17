using System.Reflection;
using CustomFields.Application.ValueTypes;
using Microsoft.Extensions.DependencyInjection;

namespace CustomFields.Application;

/// <summary>
/// CustomFields Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add CustomFields Application services.
    /// </summary>
    public static IServiceCollection AddCustomFieldsApplication(
        this IServiceCollection services)
    {
        // NOTE: All IObjectMappingRule implementations in this assembly are
        // auto-discovered by AddAstraFlowMapper via assembly scanning.
        // Do NOT register them manually here — that declares each mapping pair
        // twice and fails startup with AFD301 (duplicate-pair) diagnostics.

        services.AddSingleton<IValueTypeHandlerRegistry, ValueTypeHandlerRegistry>();

        // Individual IValueTypeHandler registrations added by Tasks 2-6:
        services.AddSingleton<IValueTypeHandler, TextValueTypeHandler>();
        services.AddSingleton<IValueTypeHandler, NumberValueTypeHandler>();
        services.AddSingleton<IValueTypeHandler, BooleanValueTypeHandler>();
        services.AddSingleton<IValueTypeHandler, DateValueTypeHandler>();
        services.AddSingleton<IValueTypeHandler, SelectValueTypeHandler>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
