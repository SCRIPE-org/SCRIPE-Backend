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
        // Individual IValueTypeHandler registrations are added by Tasks 2-6, one
        // services.AddSingleton<IValueTypeHandler, XxxValueTypeHandler>() call each --
        // do not add them here now, since no handlers exist yet.

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
