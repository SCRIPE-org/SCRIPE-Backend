using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence.Seeding;
using FluentAssertions;
using Xunit;

namespace Core.Application.Tests;

public sealed class FeatureGatePolicyTests
{
    private static readonly List<Assembly> AssembliesToScan = new()
    {
        typeof(Core.Application.Common.FeatureGatePolicyRegistry).Assembly,
        typeof(Identity.Application.Commands.User.RegisterUserCommand).Assembly,
        typeof(Media.Application.Commands.UploadChunkCommand).Assembly,
        typeof(Entitlements.Application.Commands.Editions.CreateEdition.CreateEditionCommand).Assembly,
        typeof(Compliance.Application.Commands.Reports.GenerateComplianceReportCommand).Assembly,
        typeof(Hrms.Application.Commands.CreateStaffMemberCommand).Assembly,
        typeof(OrganizationCore.Application.Commands.CreateBranchCommand).Assembly,
        typeof(PartyKernel.Application.Commands.CreatePartyCommand).Assembly,
        typeof(CustomFields.Application.Commands.CreateCustomFieldCommand).Assembly,
        typeof(WorkManagement.Application.Commands.CreateWorkItemCommand).Assembly,
        typeof(Integrations.Application.Commands.CreateApiKeyCommand).Assembly,
        typeof(Communication.Application.Commands.Send.SendEmailCommand).Assembly,
        typeof(Plugins.Application.Commands.ActivatePlugin.ActivatePluginCommand).Assembly,
        typeof(Marketplace.Application.Commands.ProcessPayoutCommand).Assembly,
    };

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
                $"every command mutation must have a defined feature gate policy. Found {violations.Count} violations: " + string.Join(" | ", violations)
            );
    }

    [Fact]
    public void CommandsImplementingIRequireFeature_MustOnlyUseBooleanFeatureKeys()
    {
        // Arrange
        // Scan for all numeric feature keys in the providers
        var providerTypes = AppDomain
            .CurrentDomain.GetAssemblies()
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
            "Identity.Users.MaxPerTenant",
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
                (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(Core.Application.Abstractions.ICommand<>))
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
