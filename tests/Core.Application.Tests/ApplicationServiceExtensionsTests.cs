using AstraFlow.Mediator;
using AwesomeAssertions;
using Core.Application;
using Core.Application.Behaviors;
using Core.Application.Events;
using Core.Domain.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Tests;

/// <summary>
/// Verifies that <see cref="ApplicationServiceExtensions.AddCoreApplication"/> registers
/// the AstraFlow pipeline behaviors in the correct security-critical order.
/// The pipeline is now hardcoded — there is no config-driven ordering.
/// </summary>
public sealed class ApplicationServiceExtensionsTests
{
    [Fact]
    public void AddCoreApplication_RegistersPipelineInSecurityCriticalOrder()
    {
        var services = new ServiceCollection();

        services.AddCoreApplication();

        var pipelineTypes = services
            .Where(descriptor => descriptor.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(descriptor => descriptor.ImplementationType)
            .ToArray();

        // Order is hardcoded in DependencyInjection.cs — do not reorder without security review.
        pipelineTypes
            .Should()
            .Equal(
                typeof(LoggingBehavior<,>),
                typeof(ValidationBehavior<,>),
                typeof(FeatureCheckBehavior<,>),
                typeof(FieldRestrictionEnforcementBehavior<,>),
                typeof(WebhookDispatchBehavior<,>),
                typeof(CachingBehavior<,>)
            );
    }

    [Fact]
    public void AddCoreApplication_ValidationRunsBeforeCaching()
    {
        var services = new ServiceCollection();
        services.AddCoreApplication();

        var pipelineTypes = services
            .Where(d => d.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(d => d.ImplementationType)
            .ToList();

        var validationIdx = pipelineTypes.IndexOf(typeof(ValidationBehavior<,>));
        var cachingIdx = pipelineTypes.IndexOf(typeof(CachingBehavior<,>));

        validationIdx
            .Should()
            .BeLessThan(
                cachingIdx,
                "Validation must run before Caching to prevent returning cached results for invalid requests."
            );
    }

    [Fact]
    public void AddCoreApplication_FeatureCheckRunsBeforeCaching()
    {
        var services = new ServiceCollection();
        services.AddCoreApplication();

        var pipelineTypes = services
            .Where(d => d.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(d => d.ImplementationType)
            .ToList();

        var featureCheckIdx = pipelineTypes.IndexOf(typeof(FeatureCheckBehavior<,>));
        var cachingIdx = pipelineTypes.IndexOf(typeof(CachingBehavior<,>));

        featureCheckIdx
            .Should()
            .BeLessThan(
                cachingIdx,
                "FeatureCheck must run before Caching to prevent serving cached responses to unauthorised feature requests."
            );
    }

    [Fact]
    public void AddCoreApplication_RegistersExactlySixPipelineBehaviors()
    {
        var services = new ServiceCollection();
        services.AddCoreApplication();

        var pipelineCount = services.Count(d => d.ServiceType == typeof(IPipelineBehavior<,>));

        pipelineCount
            .Should()
            .Be(
                6,
                "the pipeline must contain exactly: Logging, Validation, FeatureCheck, "
                    + "FieldRestrictionEnforcement, WebhookDispatch, Caching."
            );
    }

    /// <summary>Confirms Core Application registers the committed entity-audit handler exactly once.</summary>
    [Fact]
    public void AddCoreApplication_RegistersCommittedEntityAuditOutboxHandlerExactlyOnce()
    {
        var services = new ServiceCollection();

        services.AddCoreApplication();

        var handlerType = typeof(INotificationHandler<
            DomainEventNotification<EntityChangeAuditCommittedEvent>
        >);
        var registrations = services
            .Where(descriptor => descriptor.ServiceType == handlerType)
            .ToArray();

        registrations.Should().ContainSingle();
        registrations[0]
            .ImplementationType.Should()
            .Be(typeof(EntityChangeAuditCommittedEventHandler));
    }
}
