using System.Reflection;
using AstraFlow.Mapper;
using Microsoft.Extensions.DependencyInjection;
using Core.Application.Abstractions;
using CRM.Application.Catalogs;
using CRM.Application.Services;

namespace CRM.Application;

/// <summary>
/// CRM Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add CRM Application services.
    /// </summary>
    public static IServiceCollection AddCRMApplication(
        this IServiceCollection services)
    {
        // Entity-Type Registry (cross-module catalog & non-oracle existence checker)
        services.AddSingleton<IEntityTypeCatalog, CrmEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, CrmEntityExistenceChecker>();
        services.AddSingleton<Workflows.IWorkflowEngine, Workflows.UniversalWorkflowEngine>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
