using System.Reflection;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Finance.Application;

/// <summary>
/// Finance Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Finance Application services.
    /// </summary>
    public static IServiceCollection AddFinanceApplication(this IServiceCollection services)
    {
        services.AddScoped<FinanceOperationalScopeGuard>();
        services.AddSingleton<IEntityTypeCatalog, FinanceEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, FinanceEntityExistenceChecker>();

        // All IObjectMappingRule implementations in this assembly are auto-discovered
        // by AddAstraFlowMapper via assembly scanning.

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
