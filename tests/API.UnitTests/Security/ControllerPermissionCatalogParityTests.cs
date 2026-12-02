using System.Reflection;
using AstraFlow.Assertions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Authorization;
using Core.Application.Services;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace API.UnitTests.Security;

/// <summary>
/// Runtime parity guard verifying that every <see cref="PermissionRequiredAttribute"/>
/// declared on any Host/API controller or endpoint resolves to a live entry inside
/// <see cref="PermissionCatalogCache"/> compiled from all module permission providers.
/// </summary>
public sealed class ControllerPermissionCatalogParityTests
{
    private static IReadOnlyList<IModulePermissionProvider> LoadAllPermissionProviders()
    {
        var apiAssembly = typeof(API.Extensions.MiddlewarePipeline).Assembly;
        var candidateAssemblies = new HashSet<Assembly> { apiAssembly };

        foreach (var referenced in apiAssembly.GetReferencedAssemblies())
        {
            if (
                referenced.Name is not null
                && referenced.Name.EndsWith(".Infrastructure", StringComparison.Ordinal)
            )
            {
                candidateAssemblies.Add(Assembly.Load(referenced));
            }
        }

        return candidateAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                typeof(IModulePermissionProvider).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract
            )
            .Distinct()
            .Select(t => (IModulePermissionProvider)Activator.CreateInstance(t)!)
            .ToList();
    }

    [Fact]
    public void AllControllerPermissionRequiredAttributes_MustExistInCompiledPermissionCatalogCache()
    {
        var providers = LoadAllPermissionProviders();
        providers.Count.Should().BeGreaterThanOrEqualTo(19);

        var catalog = new PermissionCatalogCache(providers);
        var apiAssembly = typeof(API.Extensions.MiddlewarePipeline).Assembly;

        var controllerTypes = apiAssembly
            .GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract)
            .ToList();

        controllerTypes.Should().NotBeEmpty();

        var missing = new List<string>();
        var checkedAttributeCount = 0;

        foreach (var controller in controllerTypes)
        {
            foreach (
                var attr in controller.GetCustomAttributes<PermissionRequiredAttribute>(
                    inherit: true
                )
            )
            {
                checkedAttributeCount++;
                if (catalog.GetByCode(attr.Permission) is null)
                    missing.Add($"{controller.Name} [class] -> '{attr.Permission}'");
            }

            foreach (
                var method in controller.GetMethods(
                    BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly
                )
            )
            {
                foreach (
                    var attr in method.GetCustomAttributes<PermissionRequiredAttribute>(
                        inherit: true
                    )
                )
                {
                    checkedAttributeCount++;
                    if (catalog.GetByCode(attr.Permission) is null)
                        missing.Add($"{controller.Name}.{method.Name} -> '{attr.Permission}'");
                }
            }
        }

        checkedAttributeCount.Should().BeGreaterThan(50);
        missing
            .Should()
            .BeEmpty(
                "every controller/action [PermissionRequired] must map to a registered PermissionCatalogCache entry so live feature-gating never rejects a valid endpoint."
            );
    }
}
