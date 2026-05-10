using Core.Application;
using Core.Application.Behaviors;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Tests;

public sealed class ApplicationServiceExtensionsTests
{
    [Fact]
    public void AddCoreApplication_UsesConfiguredPipelineOrder()
    {
        var configuration = BuildConfiguration(
            new Dictionary<string, string?>
            {
                ["Mediator:ValidateRequestHandlerCoverage"] = "false",
                ["Mediator:PipelineOrder:0"] = PipelineBehaviorNames.Logging,
                ["Mediator:PipelineOrder:1"] = PipelineBehaviorNames.Validation,
                ["Mediator:PipelineOrder:2"] = PipelineBehaviorNames.FeatureCheck,
                ["Mediator:PipelineOrder:3"] = PipelineBehaviorNames.WebhookDispatch,
                ["Mediator:PipelineOrder:4"] = PipelineBehaviorNames.Caching
            });

        var services = new ServiceCollection();

        services.AddCoreApplication(configuration);

        var pipelineTypes = services
            .Where(descriptor => descriptor.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(descriptor => descriptor.ImplementationType)
            .ToArray();

        pipelineTypes.Should().Equal(
            typeof(LoggingBehavior<,>),
            typeof(ValidationBehavior<,>),
            typeof(FeatureCheckBehavior<,>),
            typeof(WebhookDispatchBehavior<,>),
            typeof(CachingBehavior<,>));
    }

    [Fact]
    public void AddCoreApplication_RejectsUnknownPipelineBehavior()
    {
        var configuration = BuildConfiguration(
            new Dictionary<string, string?>
            {
                ["Mediator:ValidateRequestHandlerCoverage"] = "false",
                ["Mediator:PipelineOrder:0"] = "Unknown"
            });

        var services = new ServiceCollection();

        var act = () => services.AddCoreApplication(configuration);

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Unknown mediator pipeline behavior*Unknown*");
    }

    [Fact]
    public void AddCoreApplication_RejectsCachingBeforeSecurityGatesByDefault()
    {
        var configuration = BuildConfiguration(
            new Dictionary<string, string?>
            {
                ["Mediator:ValidateRequestHandlerCoverage"] = "false",
                ["Mediator:PipelineOrder:0"] = PipelineBehaviorNames.Caching,
                ["Mediator:PipelineOrder:1"] = PipelineBehaviorNames.Validation,
                ["Mediator:PipelineOrder:2"] = PipelineBehaviorNames.FeatureCheck
            });

        var services = new ServiceCollection();

        var act = () => services.AddCoreApplication(configuration);

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*Validation must run before Caching*");
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> values)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
    }
}
