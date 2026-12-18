using System.Reflection;
using API.Extensions;
using AstraFlow.Assertions;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Swashbuckle.AspNetCore.Swagger;

namespace API.UnitTests.Swagger;

/// <summary>
/// Prevents Swashbuckle <c>SwaggerGeneratorException</c> regressions caused by applying
/// <see cref="FromFormAttribute"/> directly to <see cref="IFormFile"/> parameters and verifies
/// OpenAPI document generation succeeds for <c>All</c> and per-module Swagger endpoints.
/// </summary>
public sealed class SwaggerFormFileBindingContractTests
{
    private static readonly Type[] FormFileContractTypes =
    [
        typeof(IFormFile),
        typeof(IFormFileCollection),
        typeof(IEnumerable<IFormFile>),
        typeof(IReadOnlyList<IFormFile>),
        typeof(IReadOnlyCollection<IFormFile>),
        typeof(IList<IFormFile>),
        typeof(ICollection<IFormFile>),
        typeof(IFormFile[]),
    ];

    [Fact]
    public void PublicControllerActions_MustNotApplyFromFormDirectlyToFormFileParameters()
    {
        var apiAssembly = typeof(SwaggerExtensions).Assembly;
        var controllerTypes = apiAssembly
            .GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToList();

        controllerTypes.Should().NotBeEmpty();

        var violations = new List<string>();
        foreach (var controller in controllerTypes)
        {
            var actions = controller.GetMethods(
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly
            );

            foreach (var action in actions)
            {
                foreach (var parameter in action.GetParameters())
                {
                    if (!IsFormFileParameterType(parameter.ParameterType))
                    {
                        continue;
                    }

                    if (parameter.GetCustomAttribute<FromFormAttribute>() is not null)
                    {
                        violations.Add(
                            $"{controller.FullName}.{action.Name}({parameter.ParameterType.Name} {parameter.Name})"
                        );
                    }
                }
            }
        }

        violations
            .Should()
            .BeEmpty(
                "ASP.NET Core binds IFormFile as form-file automatically; adding [FromForm] directly "
                    + "to IFormFile triggers Swashbuckle SwaggerGeneratorException. Violations: "
                    + string.Join("; ", violations)
            );
    }

    [Fact]
    public void SwaggerProvider_GeneratesAllAndPerModuleDocumentsWithoutThrowing()
    {
        var previousModule = Environment.GetEnvironmentVariable("MODULE_NAME");
        try
        {
            Environment.SetEnvironmentVariable("MODULE_NAME", null);

            var builder = WebApplication.CreateBuilder(
                new WebApplicationOptions
                {
                    EnvironmentName = "Development",
                    ApplicationName = typeof(SwaggerExtensions).Assembly.GetName().Name,
                    Args = [],
                }
            );
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Swagger:GroupByModule"] = "true" }
            );

            builder.Services.AddInfrastructureServices(builder);
            builder.Services.AddSwaggerConfiguration(builder.Configuration);

            using var provider = builder.Services.BuildServiceProvider();
            var swaggerProvider = provider.GetRequiredService<ISwaggerProvider>();

            var allDoc = swaggerProvider.GetSwagger("All");
            allDoc.Should().NotBeNull();
            allDoc.Paths.Should().NotBeNull();
            allDoc.Paths.Count.Should().BeGreaterThan(0);

            var moduleNames = typeof(SwaggerExtensions)
                .Assembly.GetTypes()
                .Where(t =>
                    t.IsClass
                    && !t.IsAbstract
                    && t.GetCustomAttribute<BelongsToModuleAttribute>() is not null
                )
                .Select(t => t.GetCustomAttribute<BelongsToModuleAttribute>()!.ModuleName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();

            moduleNames.Should().Contain("Hrms");

            foreach (var moduleName in moduleNames)
            {
                var moduleDoc = swaggerProvider.GetSwagger(moduleName);
                moduleDoc.Should().NotBeNull($"Swagger doc for module '{moduleName}' must build");
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("MODULE_NAME", previousModule);
        }
    }

    private static bool IsFormFileParameterType(Type parameterType) =>
        FormFileContractTypes.Contains(parameterType);
}
