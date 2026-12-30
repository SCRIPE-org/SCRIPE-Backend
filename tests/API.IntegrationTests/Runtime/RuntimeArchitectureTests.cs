using System.Reflection;
using API.Extensions;
using API.Filters;
using AstraFlow.Assertions;
using Core.Application.Settings;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.IntegrationTests.Runtime;

public sealed partial class RuntimeArchitectureTests
{
    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void ApiControllers_AllHaveBelongsToModule()
    {
        var missing = GetApiControllerTypes()
            .Where(t => t.GetCustomAttribute<BelongsToModuleAttribute>(inherit: false) is null)
            .Select(t => t.FullName)
            .OrderBy(name => name)
            .ToList();

        missing
            .Should()
            .BeEmpty("every Host/API controller must declare its runtime controller label");
    }

    /// <summary>
    /// Reflection (used by this test, <see cref="ModuleControllerFeatureProvider"/> and
    /// <c>SwaggerExtensions</c>) resolves <see cref="BelongsToModuleAttribute"/> correctly whether the
    /// attribute is referenced by its short name (<c>[BelongsToModule("X")]</c>, requires a
    /// <c>using Core.Infrastructure.Architecture;</c>) or fully-qualified
    /// (<c>[Core.Infrastructure.Architecture.BelongsToModule("X")]</c>) — both compile to the same
    /// attribute type, so the .NET runtime never mis-detects a controller's module.
    ///
    /// Source-text tooling outside the .NET runtime (e.g.
    /// reports/system-recovery/tools/generate-manifests.mjs) does not have that luxury: it greps
    /// controller files with a regex anchored on the short form and silently reports the fully
    /// qualified spelling as "missing [BelongsToModule]". That produced a false-positive finding
    /// (F-07) against SamlServerController.cs, which has always carried the attribute.
    ///
    /// Enforce the short form everywhere so every controller stays discoverable by both
    /// reflection-based and text-based scanners, and so this specific false positive cannot recur.
    /// </summary>
    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void ApiControllers_UseShortFormBelongsToModuleAttribute()
    {
        var controllersDir = Path.Combine(
            FindControllersDirectory(),
            "src",
            "Host",
            "API",
            "Controllers"
        );
        var fullyQualifiedAttribute = MyRegex();
        var shortFormAttribute = MyRegex1();

        var offenders = Directory
            .GetFiles(controllersDir, "*Controller.cs", SearchOption.AllDirectories)
            .Where(file =>
            {
                var text = File.ReadAllText(file);
                return fullyQualifiedAttribute.IsMatch(text) && !shortFormAttribute.IsMatch(text);
            })
            .Select(Path.GetFileName)
            .OrderBy(name => name)
            .ToList();

        offenders
            .Should()
            .BeEmpty(
                "controllers must declare [BelongsToModule(\"X\")] in short form (with a "
                    + "`using Core.Infrastructure.Architecture;`) — a fully-qualified reference is runtime-safe "
                    + "but breaks text-based scanners such as reports/system-recovery/tools/generate-manifests.mjs"
            );
    }

    [Theory]
    [MemberData(nameof(ControllerExposureCases))]
    [Trait("Category", "RuntimeArchitecture")]
    public void ModuleControllerFeatureProvider_FiltersControllersByServerRole(
        string? moduleName,
        string[] expectedLabels,
        string[] forbiddenLabels
    )
    {
        using var _ = new EnvironmentVariableScope("MODULE_NAME", moduleName);
        var feature = CreateControllerFeature();

        new ModuleControllerFeatureProvider(CreateRuntimeConfiguration()).PopulateFeature(
            [],
            feature
        );

        var labels = feature
            .Controllers.Select(t => t.GetCustomAttribute<BelongsToModuleAttribute>()?.ModuleName)
            .Where(label => !string.IsNullOrWhiteSpace(label))
            .Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(label => label)
            .ToList();

        labels.Should().BeEquivalentTo(expectedLabels);
        if (forbiddenLabels.Length > 0)
        {
            labels.Should().NotContain(label => forbiddenLabels.Contains(label));
        }
    }

    [Theory]
    [InlineData(null, true, true)]
    [InlineData("Identity", true, true)]
    [InlineData("Auth", true, true)]
    [InlineData("Entitlements", false, false)]
    [InlineData("Gateway", false, false)]
    [Trait("Category", "RuntimeArchitecture")]
    public void SignupControllers_AreVisibleOnlyOnSignupCapableRuntimeSurfaces(
        string? moduleName,
        bool expectSelfServiceSignup,
        bool expectCheckoutSignup
    )
    {
        using var _ = new EnvironmentVariableScope("MODULE_NAME", moduleName);
        var feature = CreateControllerFeature();

        new ModuleControllerFeatureProvider(CreateRuntimeConfiguration()).PopulateFeature(
            [],
            feature
        );

        var names = feature
            .Controllers.Select(t => t.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        names.Contains("SelfServiceSignupController").Should().Be(expectSelfServiceSignup);
        names.Contains("SignupCheckoutController").Should().Be(expectCheckoutSignup);
    }

    [Theory]
    [InlineData("Identity", true, true, true)]
    [InlineData("Auth", true, true, true)]
    [InlineData("Entitlements", false, true, false)]
    [InlineData("Compliance", false, false, false)]
    [InlineData("Plugins", false, false, false)]
    [InlineData("Marketplace", false, false, false)]
    [InlineData("Gateway", false, false, false)]
    [Trait("Category", "RuntimeArchitecture")]
    public void DynamicModuleName_MapsServerRolesToServiceModules(
        string moduleName,
        bool expectsIdentityServices,
        bool expectsEntitlementsServices,
        bool expectsIdentityRuntimeFoundations
    )
    {
        var dynamicModuleName = new DynamicModuleName(moduleName, CreateRuntimeConfiguration());

        dynamicModuleName
            .Equals("Identity", StringComparison.OrdinalIgnoreCase)
            .Should()
            .Be(expectsIdentityServices);
        dynamicModuleName
            .Equals("Entitlements", StringComparison.OrdinalIgnoreCase)
            .Should()
            .Be(expectsEntitlementsServices);
        dynamicModuleName
            .Equals("CustomFields", StringComparison.OrdinalIgnoreCase)
            .Should()
            .Be(expectsIdentityRuntimeFoundations);
        dynamicModuleName
            .Equals("Media", StringComparison.OrdinalIgnoreCase)
            .Should()
            .Be(expectsIdentityRuntimeFoundations);
        dynamicModuleName
            .Equals("Communication", StringComparison.OrdinalIgnoreCase)
            .Should()
            .Be(expectsIdentityRuntimeFoundations);
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void CommittedServerRoleTemplates_ConfigureRequiredServicesForIdentityAndAuth()
    {
        var root = FindControllersDirectory();
        var requiredIdentityServices = new[]
        {
            "Identity",
            "Entitlements",
            "CustomFields",
            "Media",
            "Communication",
        };

        var filesToVerify = new List<(string FileName, string[] Roles)>
        {
            ("appsettings.example.json", ["Identity", "Auth"]),
            ("appsettings.Oracle.example.json", ["Identity", "Auth"]),
            ("appsettings.PostgreSQL.example.json", ["Identity", "Auth"]),
            ("appsettings.ServerRole.Identity.example.json", ["Identity"]),
        };

        foreach (var localFile in new[] { "appsettings.json", "appsettings.Production.json" })
        {
            var localPath = Path.Combine(root, "src", "Host", "API", localFile);
            if (File.Exists(localPath))
            {
                filesToVerify.Add((localFile, ["Identity", "Auth"]));
            }
        }

        var parseOptions = new System.Text.Json.JsonDocumentOptions
        {
            CommentHandling = System.Text.Json.JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        foreach (var (fileName, roles) in filesToVerify)
        {
            var path = Path.Combine(root, "src", "Host", "API", fileName);
            using var doc = System.Text.Json.JsonDocument.Parse(
                File.ReadAllText(path),
                parseOptions
            );
            var serverRoles = doc
                .RootElement.GetProperty("Architecture")
                .GetProperty("ServerRoles");

            foreach (var role in roles)
            {
                var services = serverRoles
                    .GetProperty(role)
                    .GetProperty("Services")
                    .EnumerateArray()
                    .Select(e => e.GetString())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Cast<string>()
                    .ToArray();

                foreach (var requiredService in requiredIdentityServices)
                {
                    services.Should().Contain(requiredService, $"{fileName} role {role}");
                }
            }
        }
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void CoreInfrastructure_RegistersFailClosedFallbackSmsSender_WhenCommunicationAbsent()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = "super-secret-key-that-is-at-least-32-chars-long",
                }
            )
            .Build();

        services.AddCoreInfrastructure(config);
        using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();

        var smsSender =
            scope.ServiceProvider.GetService<Core.Application.Abstractions.ISmsSender>();
        smsSender.Should().NotBeNull();
        smsSender.Should().BeOfType<Core.Infrastructure.Services.NullSmsSender>();
    }

    [Theory]
    [InlineData("Gateway", "Microservice", true, true)]
    [InlineData("Identity", "Microservice", true, false)]
    [InlineData("Gateway", "Monolith", true, false)]
    [InlineData("Gateway", "Microservice", false, false)]
    [Trait("Category", "RuntimeArchitecture")]
    public void GatewayConfiguration_RegistersYarpOnlyForGatewayServerRole(
        string moduleName,
        string architectureMode,
        bool includeServiceDiscovery,
        bool expectedYarpRegistration
    )
    {
        using var _ = new EnvironmentVariableScope("MODULE_NAME", moduleName);
        var services = new ServiceCollection();

        services.AddGatewayConfiguration(
            CreateRuntimeConfiguration(architectureMode, includeServiceDiscovery)
        );

        services
            .Any(d =>
                d.ServiceType.FullName == "Yarp.ReverseProxy.Configuration.IProxyConfigProvider"
            )
            .Should()
            .Be(expectedYarpRegistration);
    }

    [Theory]
    [InlineData(null, true, false)]
    [InlineData("Identity", true, false)]
    [InlineData("Auth", true, false)]
    [InlineData("Entitlements", true, true)]
    [InlineData("Plugins", true, true)]
    [InlineData("Gateway", true, true)]
    [InlineData("Identity", false, true)]
    [Trait("Category", "RuntimeArchitecture")]
    public void RequireSignupRuntimeAttribute_AllowsOnlyMonolithOrCompositeSignupRoles(
        string? moduleName,
        bool signupEnabled,
        bool expectBlocked
    )
    {
        using var _ = new EnvironmentVariableScope("MODULE_NAME", moduleName);
        var context = CreateSignupActionContext(signupEnabled);

        new RequireSignupRuntimeAttribute().OnActionExecuting(context);

        if (expectBlocked)
        {
            context.Result.Should().BeOfType<ObjectResult>();
            ((ObjectResult)context.Result!)
                .StatusCode.Should()
                .Be(StatusCodes.Status503ServiceUnavailable);
        }
        else
        {
            context.Result.Should().BeNull();
        }
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void RabbitMqEventBus_UsesMassTransitPublishEndpoint()
    {
        var source = File.ReadAllText(
            Path.Combine(
                FindBackendRoot(),
                "src",
                "Core",
                "Core.Infrastructure",
                "Events",
                "RabbitMqEventBus.cs"
            )
        );

        source.Should().Contain("IPublishEndpoint");
        source.Should().Contain("_publishEndpoint.Publish");
        source.Should().NotContain("_fallback.PublishAsync");
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void Configuration_DoesNotUseLegacyFeatureFlagsSection()
    {
        var backendRoot = FindBackendRoot();
        var apiRoot = Path.Combine(backendRoot, "src", "Host", "API");
        var configFiles = new[]
        {
            "appsettings.json",
            "appsettings.example.json",
            "appsettings.Oracle.example.json",
        };

        foreach (var fileName in configFiles)
        {
            var config = new ConfigurationBuilder()
                .AddJsonFile(Path.Combine(apiRoot, fileName))
                .Build();

            config.GetSection("FeatureFlags").Exists().Should().BeFalse();
        }

        var envExample = File.ReadAllText(Path.Combine(apiRoot, ".env.example"));
        envExample.Should().NotContain("FeatureFlags__");
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void EntitlementsBoundaryComments_FenceKnownTemporaryBusinessConcepts()
    {
        var backendRoot = FindBackendRoot();
        var requiredBoundaryFiles = new[]
        {
            Path.Combine(
                backendRoot,
                "src",
                "Modules",
                "Entitlements",
                "Entitlements.Domain",
                "Entities",
                "Invoice.cs"
            ),
            Path.Combine(
                backendRoot,
                "src",
                "Modules",
                "Entitlements",
                "Entitlements.Domain",
                "Entities",
                "TenantPlan.cs"
            ),
            Path.Combine(
                backendRoot,
                "src",
                "Modules",
                "Entitlements",
                "Entitlements.Domain",
                "Entities",
                "CustomerAccountSubscription.cs"
            ),
        };

        foreach (var file in requiredBoundaryFiles)
        {
            var contents = File.ReadAllText(file);
            (
                contents.Contains("Boundary note")
                || contents.Contains("This is not a tenant-customer business invoice")
            )
                .Should()
                .BeTrue();
        }
    }

    public static TheoryData<string?, string[], string[]> ControllerExposureCases =>
        new()
        {
            {
                null,
                [
                    "Academy",
                    "Analytics",
                    "Auth",
                    "CatalogPricing",
                    "Communication",
                    "Compliance",
                    "CRM",
                    "CustomFields",
                    "Customization",
                    "DataTransfer",
                    "Entitlements",
                    "Finance",
                    "Hrms",
                    "Identity",
                    "Integrations",
                    "Marketplace",
                    "Media",
                    "OrganizationCore",
                    "Contacts",
                    "Plugins",
                    "SportsCore",
                    "System",
                    "Venue",
                    "WorkManagement",
                ],
                []
            },
            {
                "Academy",
                ["Academy"],
                [
                    "Auth",
                    "Compliance",
                    "Entitlements",
                    "Identity",
                    "Integrations",
                    "Marketplace",
                    "Plugins",
                    "Venue",
                ]
            },
            {
                "Identity",
                ["Auth", "Communication", "Customization", "Identity", "Media", "System"],
                ["Compliance", "Entitlements", "Integrations", "Marketplace", "Plugins"]
            },
            {
                "Auth",
                ["Auth", "Communication", "Customization", "Media", "System"],
                ["Compliance", "Entitlements", "Identity", "Integrations", "Marketplace", "Plugins"]
            },
            {
                "Entitlements",
                ["Entitlements"],
                ["Auth", "Compliance", "Identity", "Integrations", "Marketplace", "Plugins"]
            },
            {
                "Compliance",
                ["Compliance"],
                ["Auth", "Entitlements", "Identity", "Integrations", "Marketplace", "Plugins"]
            },
            {
                "Plugins",
                ["Plugins"],
                ["Auth", "Compliance", "Entitlements", "Identity", "Integrations", "Marketplace"]
            },
            {
                "Marketplace",
                ["Marketplace"],
                ["Auth", "Compliance", "Entitlements", "Identity", "Integrations", "Plugins"]
            },
            {
                "Integrations",
                ["Integrations"],
                ["Auth", "Compliance", "Entitlements", "Identity", "Marketplace", "Plugins"]
            },
            {
                "Gateway",
                [],
                [
                    "Auth",
                    "Compliance",
                    "Entitlements",
                    "Identity",
                    "Integrations",
                    "Marketplace",
                    "Plugins",
                ]
            },
        };

    private static ControllerFeature CreateControllerFeature()
    {
        var feature = new ControllerFeature();
        foreach (var controllerType in GetApiControllerTypes())
        {
            feature.Controllers.Add(controllerType.GetTypeInfo());
        }

        return feature;
    }

    private static IReadOnlyList<Type> GetApiControllerTypes() =>
        typeof(Program)
            .Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t))
            .Where(t => t.GetCustomAttribute<ApiControllerAttribute>(inherit: false) is not null)
            .OrderBy(t => t.Name)
            .ToList();

    private static IConfiguration CreateRuntimeConfiguration(
        string architectureMode = "Microservice",
        bool includeServiceDiscovery = true
    )
    {
        var values = new Dictionary<string, string?>
        {
            ["Architecture:Mode"] = architectureMode,
            ["Architecture:ServerRoles:Identity:Controllers:0"] = "Identity",
            ["Architecture:ServerRoles:Identity:Controllers:1"] = "Auth",
            ["Architecture:ServerRoles:Identity:Controllers:2"] = "System",
            ["Architecture:ServerRoles:Identity:Controllers:3"] = "Communication",
            ["Architecture:ServerRoles:Identity:Controllers:4"] = "Media",
            ["Architecture:ServerRoles:Identity:Controllers:5"] = "Customization",
            ["Architecture:ServerRoles:Identity:Services:0"] = "Identity",
            ["Architecture:ServerRoles:Identity:Services:1"] = "Entitlements",
            ["Architecture:ServerRoles:Identity:Services:2"] = "CustomFields",
            ["Architecture:ServerRoles:Identity:Services:3"] = "Media",
            ["Architecture:ServerRoles:Identity:Services:4"] = "Communication",
            ["Architecture:ServerRoles:Auth:Controllers:0"] = "Auth",
            ["Architecture:ServerRoles:Auth:Controllers:1"] = "System",
            ["Architecture:ServerRoles:Auth:Controllers:2"] = "Communication",
            ["Architecture:ServerRoles:Auth:Controllers:3"] = "Media",
            ["Architecture:ServerRoles:Auth:Controllers:4"] = "Customization",
            ["Architecture:ServerRoles:Auth:Services:0"] = "Identity",
            ["Architecture:ServerRoles:Auth:Services:1"] = "Entitlements",
            ["Architecture:ServerRoles:Auth:Services:2"] = "CustomFields",
            ["Architecture:ServerRoles:Auth:Services:3"] = "Media",
            ["Architecture:ServerRoles:Auth:Services:4"] = "Communication",
            ["Architecture:ServerRoles:Entitlements:Controllers:0"] = "Entitlements",
            ["Architecture:ServerRoles:Entitlements:Services:0"] = "Entitlements",
            ["Architecture:ServerRoles:Compliance:Controllers:0"] = "Compliance",
            ["Architecture:ServerRoles:Compliance:Services:0"] = "Compliance",
            ["Architecture:ServerRoles:Plugins:Controllers:0"] = "Plugins",
            ["Architecture:ServerRoles:Plugins:Services:0"] = "Plugins",
            ["Architecture:ServerRoles:Marketplace:Controllers:0"] = "Marketplace",
            ["Architecture:ServerRoles:Marketplace:Services:0"] = "Marketplace",
            ["Architecture:ServerRoles:Integrations:Controllers:0"] = "Integrations",
            ["Architecture:ServerRoles:Integrations:Services:0"] = "Integrations",
            ["Architecture:ServerRoles:Academy:Controllers:0"] = "Academy",
            ["Architecture:ServerRoles:Academy:Services:0"] = "Academy",
        };

        if (includeServiceDiscovery)
        {
            values["ServiceDiscovery:Services:Identity"] = "http://localhost:5001";
            values["ServiceDiscovery:Services:Entitlements"] = "http://localhost:5004";
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static ActionExecutingContext CreateSignupActionContext(bool signupEnabled)
    {
        var services = new ServiceCollection();
        services.AddSingleton(CreateRuntimeConfiguration());
        services.AddLogging();
        services.Configure<SignupSettings>(o => o.Enabled = signupEnabled);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider(),
        };

        var actionContext = new ActionContext(
            httpContext,
            new RouteData(),
            new ControllerActionDescriptor()
        );

        return new ActionExecutingContext(
            actionContext,
            [],
            new Dictionary<string, object?>(),
            controller: new object()
        );
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public async Task DeploymentModeValidator_GatewayWithoutServiceDiscovery_Throws()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Architecture:Mode"] = "Gateway" }
            )
            .Build();

        var archOptions = Microsoft.Extensions.Options.Options.Create(
            new ArchitectureOptions { Mode = "Gateway" }
        );
        using var _ = new EnvironmentVariableScope("MODULE_NAME", "Gateway");

        var validator = new DeploymentModeValidator(
            configuration,
            archOptions,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<DeploymentModeValidator>.Instance
        );

        var act = () => validator.StartAsync(CancellationToken.None);
        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*Gateway mode requires 'ServiceDiscovery:Services'*");
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void GatewayMode_DiscoversZeroBackgroundJobs()
    {
        using var _ = new EnvironmentVariableScope("MODULE_NAME", "Gateway");
        var services = new ServiceCollection();

        services.AddTransient<IAutoRegisteredJob, MockIdentityJob>();
        services.AddTransient<IAutoRegisteredJob, MockOutboxJob>();

        var config = new ConfigurationBuilder().Build();
        services.AddSingleton<IConfiguration>(config);

        var settings = new BackgroundJobsSettings { Enabled = true };

        var method = typeof(BackgroundJobsConfiguration).GetMethod(
            "DiscoverJobs",
            BindingFlags.NonPublic | BindingFlags.Static
        )!;

        var sp = services.BuildServiceProvider();
        var result = (System.Collections.IList)method.Invoke(null, [sp, settings])!;

        result.Count.Should().Be(0, "Gateway must run zero background jobs");
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void MicroserviceMode_FiltersUnownedBackgroundJobs()
    {
        using var _ = new EnvironmentVariableScope("MODULE_NAME", "Entitlements");
        var services = new ServiceCollection();

        services.AddTransient<IAutoRegisteredJob, MockIdentityJob>();
        services.AddTransient<IAutoRegisteredJob, MockOutboxJob>(); // no ownership = runs everywhere

        var config = new ConfigurationBuilder().Build();
        services.AddSingleton<IConfiguration>(config);

        var settings = new BackgroundJobsSettings { Enabled = true };

        var method = typeof(BackgroundJobsConfiguration).GetMethod(
            "DiscoverJobs",
            BindingFlags.NonPublic | BindingFlags.Static
        )!;

        var sp = services.BuildServiceProvider();
        var result = (System.Collections.IList)method.Invoke(null, [sp, settings])!;

        result.Count.Should().Be(1);
        var jobType = result[0]!.GetType().GetProperty("JobType")!.GetValue(result[0]) as Type;
        jobType.Should().Be(typeof(MockOutboxJob));
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void CoreJwtAuth_IsAvailableForNonIdentityServices()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = "super-secret-key-that-is-at-least-32-chars-long",
                }
            )
            .Build();

        services.AddJwtAuthentication(config);
        var sp = services.BuildServiceProvider();

        var authService =
            sp.GetService<Microsoft.AspNetCore.Authentication.IAuthenticationService>();
        authService.Should().NotBeNull();
    }

    [JobOwnership("Identity")]
    private class MockIdentityJob : IAutoRegisteredJob
    {
        public string JobId => "mock-identity";
        public string CronExpression => "* * * * *";

        public Task ExecuteAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private class MockOutboxJob : IAutoRegisteredJob
    {
        public string JobId => "mock-outbox";
        public string CronExpression => "* * * * *";

        public Task ExecuteAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private static string FindBackendRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var appsettings = Path.Combine(
                directory.FullName,
                "src",
                "Host",
                "API",
                "appsettings.json"
            );
            if (File.Exists(appsettings))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate SCRIPE-Backend root from test output directory."
        );
    }

    /// <summary>
    /// Same walk-up-to-root strategy as <see cref="FindBackendRoot"/>, but anchored on
    /// src/Host/API/API.csproj instead of appsettings.json. appsettings.json is gitignored
    /// (only the *.example.json variants are committed — see .gitignore), so it does not exist in a
    /// fresh checkout and FindBackendRoot() throws there. This test only needs to enumerate
    /// controller source files, so it does not need appsettings.json to exist.
    /// </summary>
    private static string FindControllersDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var marker = Path.Combine(directory.FullName, "src", "Host", "API", "API.csproj");
            if (File.Exists(marker))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate SCRIPE-Backend root from test output directory."
        );
    }

    private sealed class EnvironmentVariableScope : IDisposable
    {
        private readonly string _name;
        private readonly string? _previousValue;

        public EnvironmentVariableScope(string name, string? value)
        {
            _name = name;
            _previousValue = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        public void Dispose() => Environment.SetEnvironmentVariable(_name, _previousValue);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"\[\s*[\w.]+\.BelongsToModule\(")]
    private static partial System.Text.RegularExpressions.Regex MyRegex();

    [System.Text.RegularExpressions.GeneratedRegex(@"\[\s*BelongsToModule\(")]
    private static partial System.Text.RegularExpressions.Regex MyRegex1();
}
