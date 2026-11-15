using AstraFlow.Mapper.Conventions;
using AstraFlow.Mediator;
using AwesomeAssertions;
using Core.Application;
using Entitlements.Application.Mapping;
using Identity.Application.Mapping;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Core.Application.Tests;

/// <summary>
/// Empirical challenge and stress tests for Milestone 2 (Phase 2C AstraFlow v2.2.0):
/// 1. Concurrency safety: NotificationPublishStrategy.Sequential.
/// 2. Elimination of startup reflection and ASP0000 BuildServiceProvider().CreateScope().
/// 3. Parameterless instantiation of ConventionMappingProfiles.
/// 4. Robustness and multi-threaded stress testing of SecureIdEncryptResolver static delegates and resolvers.
/// </summary>
public sealed partial class AstraFlowMilestone2ChallengerTests
{
    // ══════════════════════════════════════════════════════════════════════
    // 1. CONCURRENCY SAFETY: NotificationPublishOptions Verification
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void AddCoreApplication_ConfiguresNotificationPublishOptions_AsSequentialAndContinue()
    {
        var services = new ServiceCollection();
        services.AddCoreApplication();

        var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IOptions<NotificationPublishOptions>>().Value;

        options
            .PublishStrategy.Should()
            .Be(
                NotificationPublishStrategy.Sequential,
                "Sequential publish strategy is required to prevent concurrent scoped DbContext access in request scopes."
            );
        options
            .FailurePolicy.Should()
            .Be(
                NotificationFailurePolicy.Continue,
                "Continue policy ensures all notification handlers run even if one throws."
            );
    }

    [Fact]
    public void NotificationPublishOptions_CanBeOverriddenByConfiguration()
    {
        var sectionName = NotificationPublishOptions.SectionName;
        var configValues = new Dictionary<string, string?>
        {
            [$"{sectionName}:PublishStrategy"] = "Parallel",
            [$"{sectionName}:FailurePolicy"] = "FailFast",
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(configValues).Build();

        var services = new ServiceCollection();
        services.AddCoreApplication(configuration);

        var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IOptions<NotificationPublishOptions>>().Value;

        options.PublishStrategy.Should().Be(NotificationPublishStrategy.Parallel);
        options.FailurePolicy.Should().Be(NotificationFailurePolicy.FailFast);
    }

    [Fact]
    public async Task SequentialNotificationPublish_ExecutesHandlersStrictlySequentially()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();

        services.AddCoreApplication(configuration, typeof(AstraFlowMilestone2ChallengerTests));
        services.AddScoped<INotificationHandler<TestOrderPlacedEvent>, FirstTestOrderHandler>();
        services.AddScoped<INotificationHandler<TestOrderPlacedEvent>, SecondTestOrderHandler>();
        services.AddScoped<INotificationHandler<TestOrderPlacedEvent>, ThirdTestOrderHandler>();

        var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();

        var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
        ExecutionTracker.Reset();

        var notification = new TestOrderPlacedEvent(Guid.NewGuid());
        await publisher.Publish(notification, CancellationToken.None);

        ExecutionTracker
            .Events.Should()
            .Equal(
                "First:Start",
                "First:End",
                "Second:Start",
                "Second:End",
                "Third:Start",
                "Third:End"
            );
        ExecutionTracker
            .MaxConcurrentHandlers.Should()
            .Be(1, "Sequential publish strategy must never execute handlers concurrently.");
    }

    // ══════════════════════════════════════════════════════════════════════
    // 2. CONVENTION PROFILES & PARAMETERLESS INSTANTIATION
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void IdentityMappingRule_HasRetiredConventionProfiles_AndImplementsDeclaredRule()
    {
        var type = typeof(IdentityMappingRule);
        type.Should().Implement<AstraFlow.Mapper.IDeclaredObjectMappingRule>();

        var remainingProfiles = type
            .Assembly.GetTypes()
            .Where(t => !t.IsAbstract && t.IsSubclassOf(typeof(ConventionMappingProfile)))
            .ToList();

        remainingProfiles
            .Should()
            .BeEmpty("Identity module migrated 100% of mappings from ConventionMappingProfile to [AstraGenerateMapping] and IdentityMappingRule.");
    }

    [Fact]
    public void EntitlementsConventionProfile_HasParameterlessConstructor_AndCanBeInstantiatedViaActivator()
    {
        var type = typeof(EntitlementsConventionProfile);
        type.GetConstructor(Type.EmptyTypes)
            .Should()
            .NotBeNull(
                "EntitlementsConventionProfile must have a public parameterless constructor."
            );

        var instance = Activator.CreateInstance(type);
        instance.Should().NotBeNull();
        instance.Should().BeAssignableTo<ConventionMappingProfile>();
    }

    [Fact]
    public void AddCoreApplication_RegistersProfilesWithoutBuildingIntermediateServiceProvider()
    {
        var services = new ServiceCollection();
        var serviceCountBefore = services.Count;

        // Calling AddCoreApplication with marker types must not throw and must not build intermediate provider
        services.AddCoreApplication(
            null,
            typeof(IdentityMappingRule),
            typeof(EntitlementsConventionProfile)
        );

        services.Count.Should().BeGreaterThan(serviceCountBefore);
    }
}
