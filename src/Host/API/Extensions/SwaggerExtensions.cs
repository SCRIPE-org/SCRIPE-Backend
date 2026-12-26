using System.Reflection;
using Core.Infrastructure.Architecture;
using Microsoft.OpenApi;

namespace API.Extensions;

/// <summary>
/// Represents the SwaggerExtensions type.
/// </summary>
public static class SwaggerExtensions
{
    /// <summary>
    /// Adds Swagger/OpenAPI documentation.
    /// When "Swagger:GroupByModule" is true, creates separate docs per module
    /// using [BelongsToModule] attribute for automatic discovery.
    /// </summary>
    public static IServiceCollection AddSwaggerConfiguration(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var groupByModule = configuration.GetValue<bool>("Swagger:GroupByModule");
        var brandName = configuration["Branding:PlatformName"] ?? "SCRIPE";
        var contactUrl = configuration["Branding:ContactUrl"] ?? "https://github.com/scripe";

        services.AddSwaggerGen(c =>
        {
            // Prevent cross-module DTO short-name collisions (e.g., Contacts.Application.DTOs.ContactResponse
            // vs CRM.Application.DTOs.Contacts.ContactResponse) from crashing /swagger/All/swagger.json.
            var schemaIdCounts = BuildSchemaShortNameCounts();
            c.CustomSchemaIds(type => ResolveUniqueSchemaId(type, schemaIdCounts));

            if (groupByModule)
            {
                // Discover all module names from controllers with [BelongsToModule]
                var moduleNames = Assembly
                    .GetExecutingAssembly()
                    .GetTypes()
                    .Where(t =>
                        t.IsClass
                        && !t.IsAbstract
                        && t.GetCustomAttribute<BelongsToModuleAttribute>() is not null
                    )
                    .Select(t => t.GetCustomAttribute<BelongsToModuleAttribute>()!.ModuleName)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => n)
                    .ToList();

                // "All" doc — shows every endpoint
                c.SwaggerDoc(
                    "All",
                    new OpenApiInfo
                    {
                        Title = $"{brandName} API — All Modules",
                        Version = "v1",
                        Description = "Complete API surface across all modules",
                    }
                );

                // Per-module docs
                foreach (var moduleName in moduleNames)
                {
                    c.SwaggerDoc(
                        moduleName,
                        new OpenApiInfo
                        {
                            Title = $"{brandName} API — {moduleName}",
                            Version = "v1",
                            Description = $"API endpoints belonging to the {moduleName} module",
                        }
                    );
                }

                // Filter: include an action in a doc only if the doc matches the controller's module
                c.DocInclusionPredicate(
                    (docName, apiDesc) =>
                    {
                        if (docName == "All")
                            return true;

                        var controllerType = apiDesc
                            .ActionDescriptor.EndpointMetadata.OfType<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>()
                            .FirstOrDefault()
                            ?.ControllerTypeInfo;

                        if (controllerType is null)
                        {
                            // Fallback: check metadata for the attribute
                            var attr = apiDesc
                                .ActionDescriptor.EndpointMetadata.OfType<BelongsToModuleAttribute>()
                                .FirstOrDefault();
                            return attr?.ModuleName.Equals(
                                    docName,
                                    StringComparison.OrdinalIgnoreCase
                                ) ?? false;
                        }

                        var moduleAttr =
                            controllerType.GetCustomAttribute<BelongsToModuleAttribute>();
                        return moduleAttr?.ModuleName.Equals(
                                docName,
                                StringComparison.OrdinalIgnoreCase
                            ) ?? false;
                    }
                );
            }
            else
            {
                // Single doc — current behavior
                c.SwaggerDoc(
                    "v1",
                    new OpenApiInfo
                    {
                        Title = $"{brandName} API",
                        Version = "v1",
                        Description =
                            "Modular Monolith API with CQRS, DDD, Dynamic RBAC, and Multi-Tenancy",
                        Contact = new OpenApiContact
                        {
                            Name = brandName,
                            Url = new Uri(contactUrl),
                        },
                    }
                );
            }

            // JWT Bearer auth — always present
            c.AddSecurityDefinition(
                "Bearer",
                new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Enter your JWT token (without 'Bearer' prefix)",
                }
            );

            c.AddSecurityRequirement(_ => new OpenApiSecurityRequirement
            {
                { new OpenApiSecuritySchemeReference("Bearer"), new List<string>() },
            });

            // Include XML comments from controllers for Swagger UI
            var xmlFilename = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
            var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFilename);
            if (File.Exists(xmlPath))
            {
                c.IncludeXmlComments(xmlPath);
            }

            // Document canonical Idempotency-Key header on all mutating endpoints in one place
            c.OperationFilter<IdempotencyHeaderOperationFilter>();
        });

        return services;
    }

    private static Dictionary<string, int> BuildSchemaShortNameCounts()
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var seenTypes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.IsDynamic)
                continue;

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t is not null).ToArray()!;
            }

            foreach (var type in types)
            {
                if (!type.IsPublic && !type.IsNestedPublic)
                    continue;
                if (type.IsGenericTypeDefinition)
                    continue;

                var identity = type.FullName;
                if (string.IsNullOrEmpty(identity) || !seenTypes.Add(identity))
                    continue;

                var shortName = GetSimpleSchemaName(type);
                counts[shortName] = counts.TryGetValue(shortName, out var existing)
                    ? existing + 1
                    : 1;
            }
        }

        return counts;
    }

    private static string ResolveUniqueSchemaId(
        Type type,
        IReadOnlyDictionary<string, int> schemaIdCounts
    )
    {
        if (type.IsGenericType)
        {
            var rawName = type.Name;
            var tickIndex = rawName.IndexOf('`');
            var baseName = tickIndex > 0 ? rawName[..tickIndex] : rawName;
            var args = string.Join(
                "And",
                type.GetGenericArguments().Select(arg => ResolveUniqueSchemaId(arg, schemaIdCounts))
            );
            return $"{baseName}Of{args}";
        }

        var shortName = GetSimpleSchemaName(type);
        if (schemaIdCounts.TryGetValue(shortName, out var count) && count <= 1)
        {
            return shortName;
        }

        var ns = type.Namespace;
        if (string.IsNullOrWhiteSpace(ns))
        {
            return shortName;
        }

        return $"{ns.Replace('.', '_')}_{shortName}";
    }

    private static string GetSimpleSchemaName(Type type)
    {
        var name = type.Name;
        var tickIndex = name.IndexOf('`');
        if (tickIndex > 0)
            name = name[..tickIndex];
        return type.IsNested && type.DeclaringType is not null
            ? $"{GetSimpleSchemaName(type.DeclaringType)}{name}"
            : name;
    }

    /// <summary>
    /// OpenAPI operation filter that documents the optional <c>Idempotency-Key</c> request header
    /// across all mutating endpoints (<c>POST</c>, <c>PUT</c>, <c>PATCH</c>, <c>DELETE</c>) in a single place.
    /// </summary>
    private sealed class IdempotencyHeaderOperationFilter
        : Swashbuckle.AspNetCore.SwaggerGen.IOperationFilter
    {
        private static readonly HashSet<string> MutatingHttpMethods = new(
            StringComparer.OrdinalIgnoreCase
        )
        {
            "POST",
            "PUT",
            "PATCH",
            "DELETE",
        };

        public void Apply(
            OpenApiOperation operation,
            Swashbuckle.AspNetCore.SwaggerGen.OperationFilterContext context
        )
        {
            var httpMethod = context.ApiDescription.HttpMethod;
            if (string.IsNullOrWhiteSpace(httpMethod) || !MutatingHttpMethods.Contains(httpMethod))
            {
                return;
            }

            operation.Parameters ??= new List<IOpenApiParameter>();
            if (
                operation.Parameters.Any(p =>
                    p.In == ParameterLocation.Header
                    && string.Equals(
                        p.Name,
                        Core.Application.Idempotency.IdempotencyConstants.HeaderName,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
            )
            {
                return;
            }

            operation.Parameters.Add(
                new OpenApiParameter
                {
                    Name = Core.Application.Idempotency.IdempotencyConstants.HeaderName,
                    In = ParameterLocation.Header,
                    Required = false,
                    Description =
                        "Optional client-generated idempotency key (max 255 chars) to safely retry mutating requests without duplicate side effects.",
                    Schema = new OpenApiSchema
                    {
                        Type = JsonSchemaType.String,
                        MaxLength = Core.Application.Idempotency.IdempotencyConstants.MaxKeyLength,
                    },
                }
            );
        }
    }

    /// <summary>
    /// Configures Swagger UI middleware with per-module endpoints when GroupByModule is enabled.
    /// </summary>
    public static WebApplication UseSwaggerConfiguration(
        this WebApplication app,
        IConfiguration configuration
    )
    {
        if (!app.Environment.IsDevelopment())
            return app;

        app.UseSwagger();

        var groupByModule = configuration.GetValue<bool>("Swagger:GroupByModule");

        app.UseSwaggerUI(c =>
        {
            if (groupByModule)
            {
                // Discover module names (same logic as AddSwaggerGen)
                var moduleNames = Assembly
                    .GetExecutingAssembly()
                    .GetTypes()
                    .Where(t =>
                        t.IsClass
                        && !t.IsAbstract
                        && t.GetCustomAttribute<BelongsToModuleAttribute>() is not null
                    )
                    .Select(t => t.GetCustomAttribute<BelongsToModuleAttribute>()!.ModuleName)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => n)
                    .ToList();

                // "All" first in the dropdown
                c.SwaggerEndpoint("/swagger/All/swagger.json", "All Modules");

                // Per-module endpoints
                foreach (var moduleName in moduleNames)
                {
                    c.SwaggerEndpoint(
                        $"/swagger/{moduleName}/swagger.json",
                        $"{moduleName} Module"
                    );
                }
            }
            else
            {
                c.SwaggerEndpoint(
                    "/swagger/v1/swagger.json",
                    $"{configuration["Branding:PlatformName"] ?? "SCRIPE"} API v1"
                );
            }

            c.RoutePrefix = string.Empty; // Serve Swagger at root
        });

        return app;
    }
}
