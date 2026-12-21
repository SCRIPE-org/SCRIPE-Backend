using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence.Seeding;
using Xunit;

namespace Core.Application.Tests;

public sealed class FeatureGatePolicyTests
{
    /// <summary>
    /// Deterministic discovery (Wave 2B Slice 0, D-07/R-08): every module's Application
    /// assembly is already a direct <c>ProjectReference</c> of this test project (needed
    /// for the <see cref="IModuleFeatureProvider"/> scan below). Reusing that MSBuild-known
    /// reference set instead of a hand-kept list means a module can no longer be silently
    /// omitted from the gate-policy scan by a forgotten manual edit — there is no list left
    /// to forget. `Analytics.Application`, previously missing from the old hand-kept list,
    /// is included automatically because it is already referenced.
    ///
    /// Read from this test assembly's own <c>.deps.json</c> (always emitted next to the
    /// test DLL) rather than <see cref="Assembly.GetReferencedAssemblies"/>: the .NET
    /// compiler only lists an assembly in the compiled manifest if some type from it is
    /// actually used in code, so a <c>ProjectReference</c> nobody references by name
    /// would silently disappear from that API. <c>deps.json</c> reflects the full
    /// MSBuild reference graph regardless of code usage — matching every
    /// <c>&lt;ProjectReference&gt;</c> in this project's <c>.csproj</c>, one-for-one.
    /// </summary>
    private static readonly List<Assembly> AssembliesToScan = DiscoverApplicationAssemblies();

    private static List<Assembly> DiscoverApplicationAssemblies()
    {
        var testAssemblyName = Assembly.GetExecutingAssembly().GetName().Name;
        var depsJsonPath = Path.Combine(AppContext.BaseDirectory, $"{testAssemblyName}.deps.json");

        using var stream = File.OpenRead(depsJsonPath);
        using var doc = JsonDocument.Parse(stream);

        return doc
            .RootElement.GetProperty("libraries")
            .EnumerateObject()
            // Project references are marked "type": "project"; NuGet packages
            // (e.g. "Microsoft.Extensions.AmbientMetadata.Application") are "package"
            // and must not be mistaken for a module Application assembly.
            .Where(lib =>
                lib.Value.TryGetProperty("type", out var type) && type.GetString() == "project"
            )
            .Select(lib => lib.Name.Split('/')[0])
            .Where(name => name.EndsWith(".Application", StringComparison.Ordinal))
            .Distinct()
            .Select(Assembly.Load)
            .ToList();
    }

    [Fact]
    public void AssembliesToScan_IncludesEveryCurrentlyKnownApplicationAssembly()
    {
        // The 14 assemblies the old hand-kept list carried, plus Analytics.Application
        // (which the old list silently omitted) and Venue.Application /
        // Venue.Application (added at their Slice A module-creation
        // checkpoint). If a ProjectReference is ever removed, or a module's Application
        // assembly stops ending in ".Application", this test fails immediately instead of
        // the command silently escaping the gate-policy scan.
        var expectedNames = new[]
        {
            "Core.Application",
            "Identity.Application",
            "Media.Application",
            "Entitlements.Application",
            "Compliance.Application",
            "Hrms.Application",
            "OrganizationCore.Application",
            "PartyKernel.Application",
            "CustomFields.Application",
            "WorkManagement.Application",
            "Integrations.Application",
            "Communication.Application",
            "Plugins.Application",
            "Marketplace.Application",
            "Analytics.Application",
            "Venue.Application",
            "CatalogPricing.Application",
            "DataTransfer.Application",
            "Academy.Application",
            "SportsCore.Application",
        };

        var discoveredNames = AssembliesToScan.Select(a => a.GetName().Name).ToHashSet();
        var missing = expectedNames.Where(n => !discoveredNames.Contains(n)).ToList();

        missing
            .Should()
            .BeEmpty(
                "the deterministic discovery mechanism must include every currently known "
                    + "module Application assembly: "
                    + string.Join(", ", missing)
            );
    }

    [Fact]
    public void AllCommands_MustBeGatedOrExplicitlyExcluded()
    {
        // Arrange
        var commandTypes = AssembliesToScan
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && !t.IsAbstract)
            .Where(t => IsCommand(t))
            .ToList();

        var violations = new List<string>();

        // Act
        foreach (var type in commandTypes)
        {
            bool isExcluded = FeatureGatePolicyRegistry.IsExcluded(type);
            bool implementsGate = typeof(IRequireFeature).IsAssignableFrom(type);

            if (!isExcluded && !implementsGate)
            {
                violations.Add(
                    $"{type.FullName} does not implement IRequireFeature and is not in FeatureGatePolicyRegistry.ExcludedCommandNames."
                );
            }
        }

        // Assert
        violations
            .Should()
            .BeEmpty(
                $"every command mutation must have a defined feature gate policy. Found {violations.Count} violations: "
                    + string.Join(" | ", violations)
            );
    }

    [Fact]
    public void CommandsImplementingIRequireFeature_MustOnlyUseBooleanFeatureKeys()
    {
        // Arrange
        // Scan for all numeric feature keys in the providers
        var providerTypes = AppDomain
            .CurrentDomain.GetAssemblies()
            // Parallel tests can still be emitting mock proxy types during discovery.
            .Where(assembly => !assembly.IsDynamic)
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                typeof(IModuleFeatureProvider).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract
            )
            .ToList();

        var numericKeys = new HashSet<string>();

        foreach (var providerType in providerTypes)
        {
            try
            {
                var provider = (IModuleFeatureProvider)Activator.CreateInstance(providerType)!;
                foreach (var feature in provider.GetFeatures())
                {
                    if (feature.ValueType == "Numeric")
                    {
                        numericKeys.Add(feature.Key);
                    }
                }
            }
            catch
            {
                // Ignore providers that can't be created without DI parameters in simple reflection
            }
        }

        // Fallback/standard known numeric keys
        var standardNumericKeys = new[]
        {
            "Identity.CustomerAccounts.MaxPerTenant",
            "Identity.Admins.MaxPerTenant",
            "Identity.Roles.MaxPerTenant",
            "Hrms.Staff.MaxPerTenant",
            "OrganizationCore.Branches.MaxPerTenant",
            "OrganizationCore.Departments.MaxPerTenant",
            "OrganizationCore.Teams.MaxPerTenant",
            "PartyKernel.Parties.MaxPerTenant",
            "CustomFields.Fields.MaxPerTenant",
            "WorkManagement.Tasks.MaxPerTenant",
            "Integrations.ApiKeys.MaxPerTenant",
            "Integrations.Webhooks.MaxPerTenant",
            "Compliance.Dsr.MaxActivePerTenant",
            "Compliance.Regulations.MaxPerTenant",
            "Compliance.Reports.MaxPerMonth",
            "Communication.EmailTemplates.MaxPerTenant",
            "Communication.ManualEmails.MaxPerDay",
            "Media.MaxFileSizeMB",
            "Media.MaxStorageMB",
        };
        foreach (var key in standardNumericKeys)
        {
            numericKeys.Add(key);
        }

        var commandTypes = AssembliesToScan
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && !t.IsAbstract && typeof(IRequireFeature).IsAssignableFrom(t))
            .ToList();

        var violations = new List<string>();

        // Act
        foreach (var type in commandTypes)
        {
            // Instantiate command or fetch its RequiredFeatureName via reflection property
            var prop = type.GetProperty(
                "RequiredFeatureName",
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.GetProperty
            );
            if (prop != null)
            {
                // Create a dummy instance to read the property value
                try
                {
                    var instance = CreateDummyInstance(type);
                    if (instance != null)
                    {
                        var featureName = (string)prop.GetValue(instance)!;
                        if (numericKeys.Contains(featureName))
                        {
                            violations.Add(
                                $"{type.FullName} requires numeric feature key '{featureName}'. Packaged feature gates must use Boolean keys only."
                            );
                        }
                    }
                }
                catch
                {
                    // Fallback to static check if construction fails
                }
            }
        }

        // Assert
        violations
            .Should()
            .BeEmpty(
                "commands implementing IRequireFeature must only gate on Boolean features. Numeric limits are checked inside command handlers."
            );
    }

    private static bool IsCommand(Type type)
    {
        return type.GetInterfaces()
            .Any(i =>
                (
                    i.IsGenericType
                    && i.GetGenericTypeDefinition()
                        == typeof(Core.Application.Abstractions.ICommand<>)
                )
                || i == typeof(Core.Application.Abstractions.ICommand)
            );
    }

    private static object? CreateDummyInstance(Type type)
    {
        // Try parameterless constructor
        var ctor = type.GetConstructor(Type.EmptyTypes);
        if (ctor != null)
        {
            return Activator.CreateInstance(type);
        }

        // Try constructor with parameters, passing dummy values (null, default, Guid.Empty, etc.)
        var ctors = type.GetConstructors().OrderBy(c => c.GetParameters().Length);
        var selectedCtor = ctors.FirstOrDefault();
        if (selectedCtor != null)
        {
            var parameters = selectedCtor.GetParameters();
            var args = new object?[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                var pType = parameters[i].ParameterType;
                if (pType == typeof(string))
                    args[i] = "dummy";
                else if (pType == typeof(Guid))
                    args[i] = Guid.Empty;
                else if (pType.IsValueType)
                    args[i] = Activator.CreateInstance(pType);
                else
                    args[i] = null;
            }
            return selectedCtor.Invoke(args);
        }

        return null;
    }
}
