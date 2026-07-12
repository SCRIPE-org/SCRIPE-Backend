using System.Reflection;
using AstraFlow.Mapper;
using Microsoft.Extensions.DependencyInjection;

namespace PartyKernel.Application;

/// <summary>
/// PartyKernel Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add PartyKernel Application services.
    /// </summary>
    public static IServiceCollection AddPartyKernelApplication(
        this IServiceCollection services)
    {

                services.AddScoped<IObjectMappingRule, Mapping.PartyMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.PartyPersonMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.PartyOrganizationMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.PartyRoleMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.ContactPointMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.PartyRelationshipMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.MergeCandidateMappingRule>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
