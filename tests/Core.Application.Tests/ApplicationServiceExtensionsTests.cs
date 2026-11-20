using AstraFlow.Assertions;
using AstraFlow.Diagnostics;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Communication.Application.Commands.Templates;
using Core.Application;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Events;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Application.Features.Notification.Queries;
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

    [Fact]
    public void AddCoreApplication_FiltersGeneratedApiHandlersToCoreAndActiveModulesExactlyOnce()
    {
        var services = new ServiceCollection();

        services.AddCoreApplication(
            configuration: null,
            typeof(API.Extensions.ModuleRegistration),
            typeof(Communication.Application.DependencyInjection)
        );

        var coreHandlerType = typeof(IRequestHandler<
            GetUnreadCountQuery,
            Result<UnreadCountResponse>
        >);
        var coreRegistrations = services
            .Where(descriptor => descriptor.ServiceType == coreHandlerType)
            .ToArray();

        var coreRegistration = Assert.Single(coreRegistrations);
        Assert.Equal(typeof(GetUnreadCountQueryHandler), coreRegistration.ImplementationType);

        var publishHandlerType = typeof(IRequestHandler<PublishMessageTemplateCommand, Result>);
        var publishRegistration = Assert.Single(
            services,
            descriptor => descriptor.ServiceType == publishHandlerType
        );
        Assert.Equal(
            typeof(PublishMessageTemplateCommandHandler),
            publishRegistration.ImplementationType
        );

        var archiveHandlerType = typeof(IRequestHandler<ArchiveMessageTemplateCommand, Result>);
        var archiveRegistration = Assert.Single(
            services,
            descriptor => descriptor.ServiceType == archiveHandlerType
        );
        Assert.Equal(
            typeof(ArchiveMessageTemplateCommandHandler),
            archiveRegistration.ImplementationType
        );

        Assert.DoesNotContain(
            services,
            descriptor =>
                descriptor.ImplementationType?.Assembly
                == typeof(Venue.Application.Queries.GetVenueOverviewQueryHandler).Assembly
        );

        Assert.Contains(
            services,
            descriptor => descriptor.ServiceType == typeof(IGeneratedMapperMetadataProvider)
        );

        using var provider = services.BuildServiceProvider();
        var report = provider.GetRequiredService<IAstraFlowDiagnosticsReporter>().CreateReport();
        Assert.DoesNotContain(report.Findings, finding => finding.Code == "AFD103");
    }
}
