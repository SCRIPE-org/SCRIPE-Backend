using System.Reflection;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using CRM.Application.Abstractions;
using CRM.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CRM.Application;

/// <summary>
/// CRM Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add CRM Application services.
    /// </summary>
    public static IServiceCollection AddCRMApplication(this IServiceCollection services)
    {
        // Entity-Type Registry (cross-module catalog & non-oracle existence checker)
        services.AddSingleton<IEntityTypeCatalog, CrmEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, CrmEntityExistenceChecker>();
        services.AddSingleton<IWorkflowEngine, UniversalWorkflowEngine>();

        services.AddScoped<
            CRM.Application.Abstractions.ICrmTenantReferenceGuard,
            CRM.Application.Services.CrmTenantReferenceGuard
        >();
        services.AddScoped<CrmStageGovernanceDependencies>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
