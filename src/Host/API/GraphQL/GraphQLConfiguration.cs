using API.GraphQL.Types;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace API.GraphQL;

/// <summary>
/// GraphQL configuration extension — registers HotChocolate server with
/// typed queries, mutations, and all ecosystem object types.
/// </summary>
public static class GraphQLConfiguration
{
    /// <summary>
    /// Register HotChocolate GraphQL services with the NEXORA schema.
    /// </summary>
    public static IServiceCollection AddGraphQLConfiguration(this IServiceCollection services)
    {
        services
            .AddGraphQLServer()
            .AddAuthorization()
            .AddQueryType<NexoraQuery>()
            .AddMutationType<NexoraMutation>()
            // Object types
            .AddType<PluginType>()
            .AddType<IntegrationGqlType>()
            .AddType<WorkflowGqlType>()
            .AddType<WorkflowInstanceGqlType>()
            .AddType<ReportGqlType>()
            .AddType<BulkOpGqlType>()
            // Request options
            .ModifyRequestOptions(opt =>
            {
                opt.IncludeExceptionDetails =
                    Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development";
            });

        return services;
    }
}
