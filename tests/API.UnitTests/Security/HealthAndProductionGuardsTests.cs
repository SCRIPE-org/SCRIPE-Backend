using System.Net;
using System.Text.Json;
using API.Extensions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Features;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Security;

/// <summary>
/// Regression tests proving <c>/health</c> exposes only a minimal aggregate liveness payload
/// (detailed diagnostics remain exclusively on <c>/health/deep</c> under <c>PlatformAdminPolicy</c>)
/// and that <see cref="PostBuildInitialization.ValidateRequiredRuntimeProviders"/> fails fast in
/// Production when fail-open NoOp entitlements/signup providers are registered.
/// </summary>
public sealed class HealthAndProductionGuardsTests
{
    [Fact]
    public async Task HealthEndpoint_ReturnsMinimalPayloadWithoutRunningChecks_WhileDeepExposesDetails()
    {
        var checkExecuted = false;
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRouting();
        builder
            .Services.AddHealthChecks()
            .AddCheck(
                "astraflow-secret-probe",
                () =>
                {
                    checkExecuted = true;
                    return HealthCheckResult.Unhealthy("internal db hostname leaked");
                },
                tags: ["deep", "ready"]
            );
        builder.Services.AddAuthorization();

        await using var app = builder.Build();
        app.MapHealthCheckEndpoints();

        var endpoints = ((IEndpointRouteBuilder)app)
            .DataSources.SelectMany(ds => ds.Endpoints)
            .OfType<RouteEndpoint>()
            .ToDictionary(
                e => e.RoutePattern.RawText ?? string.Empty,
                e => e,
                StringComparer.OrdinalIgnoreCase
            );

        // /health must remain authenticated and return minimal aggregate-only liveness JSON
        endpoints["/health"].Metadata.GetMetadata<IAllowAnonymous>().Should().BeNull();
        endpoints["/health"].Metadata.GetMetadata<IAuthorizeData>().Should().NotBeNull();

        var healthContext = new DefaultHttpContext { RequestServices = app.Services };
        using var healthBody = new MemoryStream();
        healthContext.Response.Body = healthBody;
        await endpoints["/health"].RequestDelegate!(healthContext);

        checkExecuted.Should().BeFalse();
        healthContext.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        healthBody.Position = 0;
        using (var doc = JsonDocument.Parse(healthBody))
        {
            doc.RootElement.TryGetProperty("status", out var statusProp).Should().BeTrue();
            statusProp.GetString().Should().Be("Healthy");
            doc.RootElement.TryGetProperty("duration", out _).Should().BeTrue();
            doc.RootElement.TryGetProperty("checks", out _).Should().BeFalse();
            doc.RootElement.ToString().Should().NotContainEquivalentOf("astraflow");
            doc.RootElement.ToString().Should().NotContainEquivalentOf("internal db hostname");
        }

        // /health/deep must require PlatformAdminPolicy and serve detailed check diagnostics
        endpoints["/health/deep"].Metadata.GetMetadata<IAllowAnonymous>().Should().BeNull();
        var deepAuth = endpoints["/health/deep"].Metadata.GetMetadata<IAuthorizeData>();
        deepAuth.Should().NotBeNull();
        deepAuth!.Policy.Should().Be("PlatformAdminPolicy");

        var deepContext = new DefaultHttpContext { RequestServices = app.Services };
        using var deepBody = new MemoryStream();
        deepContext.Response.Body = deepBody;
        await endpoints["/health/deep"].RequestDelegate!(deepContext);

        checkExecuted.Should().BeTrue();
        deepBody.Position = 0;
        using var deepDoc = JsonDocument.Parse(deepBody);
        deepDoc.RootElement.TryGetProperty("checks", out var checksProp).Should().BeTrue();
        checksProp.GetArrayLength().Should().Be(1);
    }

    [Fact]
    public void ValidateRequiredRuntimeProviders_ThrowsInProduction_ForNoOpFeatureChecker()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFeatureChecker, NoOpFeatureChecker>();
        services.AddScoped<IPublicEditionProvider>(_ => Substitute.For<IPublicEditionProvider>());
        using var provider = services.BuildServiceProvider();

        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var act = () =>
            PostBuildInitialization.ValidateRequiredRuntimeProviders(
                provider,
                prodEnv,
                NullLogger.Instance
            );

        act.Should().Throw<InvalidOperationException>().WithMessage("*NoOpFeatureChecker*");
    }

    [Fact]
    public void ValidateRequiredRuntimeProviders_ThrowsInProduction_ForNoOpPublicEditionProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFeatureChecker>(_ => Substitute.For<IFeatureChecker>());
        services.AddScoped<IPublicEditionProvider, NoOpPublicEditionProvider>();
        using var provider = services.BuildServiceProvider();

        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var act = () =>
            PostBuildInitialization.ValidateRequiredRuntimeProviders(
                provider,
                prodEnv,
                NullLogger.Instance
            );

        act.Should().Throw<InvalidOperationException>().WithMessage("*NoOpPublicEditionProvider*");
    }

    [Fact]
    public void ValidateRequiredRuntimeProviders_PassesInProduction_WhenRealProvidersRegistered()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFeatureChecker>(_ => Substitute.For<IFeatureChecker>());
        services.AddScoped<IPublicEditionProvider>(_ => Substitute.For<IPublicEditionProvider>());
        using var provider = services.BuildServiceProvider();

        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var act = () =>
            PostBuildInitialization.ValidateRequiredRuntimeProviders(
                provider,
                prodEnv,
                NullLogger.Instance
            );

        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateRequiredRuntimeProviders_DoesNotThrowInDevelopment_ForNoOpProviders()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFeatureChecker, NoOpFeatureChecker>();
        services.AddScoped<IPublicEditionProvider, NoOpPublicEditionProvider>();
        using var provider = services.BuildServiceProvider();

        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);

        var act = () =>
            PostBuildInitialization.ValidateRequiredRuntimeProviders(
                provider,
                devEnv,
                NullLogger.Instance
            );

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("Gateway", true, false)]
    [InlineData("Entitlements", true, true)]
    [InlineData("Identity", true, true)]
    [InlineData("Identity", false, false)]
    [InlineData("Auth", true, true)]
    [InlineData("CustomComposite", true, true)]
    public void ValidateRequiredRuntimeProviders_ScopesNoOpPublicEditionProviderByRole(
        string moduleName,
        bool signupEnabled,
        bool shouldThrow
    )
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFeatureChecker>(_ => Substitute.For<IFeatureChecker>());
        services.AddScoped<IPublicEditionProvider, NoOpPublicEditionProvider>();
        using var provider = services.BuildServiceProvider();

        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Signup:Enabled"] = signupEnabled.ToString(),
                    ["Architecture:ServerRoles:CustomComposite:Services:0"] = "Entitlements",
                }
            )
            .Build();

        var act = () =>
            PostBuildInitialization.ValidateRequiredRuntimeProviders(
                provider,
                prodEnv,
                NullLogger.Instance,
                config,
                moduleName
            );

        if (shouldThrow)
        {
            act.Should()
                .Throw<InvalidOperationException>()
                .WithMessage("*NoOpPublicEditionProvider*");
        }
        else
        {
            act.Should().NotThrow();
        }
    }

    [Fact]
    public void ValidateRequiredRuntimeProviders_StillThrowsForNoOpFeatureCheckerOnGateway()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFeatureChecker, NoOpFeatureChecker>();
        services.AddScoped<IPublicEditionProvider>(_ => Substitute.For<IPublicEditionProvider>());
        using var provider = services.BuildServiceProvider();

        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var act = () =>
            PostBuildInitialization.ValidateRequiredRuntimeProviders(
                provider,
                prodEnv,
                NullLogger.Instance,
                moduleName: "Gateway"
            );

        act.Should().Throw<InvalidOperationException>().WithMessage("*NoOpFeatureChecker*");
    }

    [Fact]
    public async Task ModuleHealthCheck_MicroserviceMode_ProbesAnonymousReadyEndpoint()
    {
        Uri? capturedUri = null;
        var handler = new CaptureUriHandler(uri => capturedUri = uri);
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://identity:5001") };
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("HealthCheck_Identity").Returns(httpClient);

        var registry = new ModuleRegistry(NullLogger<ModuleRegistry>.Instance);
        registry.Register("Identity", "/api/v1/identity", "1.0.0");
        var arch = Options.Create(new ArchitectureOptions { Mode = "Microservice" });

        var check = new ModuleHealthCheck(
            registry,
            arch,
            NullLogger<ModuleHealthCheck>.Instance,
            factory
        );

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Healthy);
        capturedUri.Should().NotBeNull();
        capturedUri!.PathAndQuery.Should().Be("/health/ready");
    }

    private sealed class CaptureUriHandler(Action<Uri> onRequest) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri is not null)
                onRequest(request.RequestUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
