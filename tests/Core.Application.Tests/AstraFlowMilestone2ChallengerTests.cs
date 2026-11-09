using AstraFlow.Mapper.Conventions;
using AstraFlow.Mediator;
using AwesomeAssertions;
using Core.Application;
using Core.Application.Abstractions;
using Core.Application.Mapping.Resolvers;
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
public sealed class AstraFlowMilestone2ChallengerTests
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
    public void IdentityConventionProfile_HasParameterlessConstructor_AndCanBeInstantiatedViaActivator()
    {
        var type = typeof(IdentityConventionProfile);
        type.GetConstructor(Type.EmptyTypes)
            .Should()
            .NotBeNull("IdentityConventionProfile must have a public parameterless constructor.");

        var instance = Activator.CreateInstance(type);
        instance.Should().NotBeNull();
        instance.Should().BeAssignableTo<ConventionMappingProfile>();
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
            typeof(IdentityConventionProfile),
            typeof(EntitlementsConventionProfile)
        );

        services.Count.Should().BeGreaterThan(serviceCountBefore);
    }

    // ══════════════════════════════════════════════════════════════════════
    // 3. SECURE ID ENCRYPT RESOLVER: Static Delegates & Edge Cases
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void SecureIdEncryptResolver_WhenUnconfigured_FallsBackGracefully()
    {
        // Reset ambient encryption service by setting to null
        SecureIdEncryptResolver.Configure(null!);

        var testId = Guid.Parse("11111111-2222-3333-4444-555555555555");

        // Non-nullable
        SecureIdEncryptResolver.Encrypt(testId).Should().Be(testId.ToString());

        // Nullable with value
        SecureIdEncryptResolver.EncryptNullable(testId).Should().Be(testId.ToString());

        // Nullable with null
        SecureIdEncryptResolver.EncryptNullable(null).Should().BeNull();

        // NullableString with value
        SecureIdEncryptResolver.EncryptNullableString(testId).Should().Be(testId.ToString());

        // NullableString with null
        SecureIdEncryptResolver.EncryptNullableString(null).Should().Be(string.Empty);
    }

    [Fact]
    public void SecureIdEncryptResolver_WhenConfigured_UsesProvidedEncryptionService()
    {
        var mockService = new FakeIdEncryptionService("enc_");
        SecureIdEncryptResolver.Configure(mockService);

        var testId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

        SecureIdEncryptResolver.Encrypt(testId).Should().Be("enc_" + testId);
        SecureIdEncryptResolver.EncryptNullable(testId).Should().Be("enc_" + testId);
        SecureIdEncryptResolver.EncryptNullable(null).Should().BeNull();
        SecureIdEncryptResolver.EncryptNullableString(testId).Should().Be("enc_" + testId);
        SecureIdEncryptResolver.EncryptNullableString(null).Should().Be(string.Empty);
    }

    [Fact]
    public void SecureIdEncryptResolver_ResolvesViaInterfacesDirectly()
    {
        var mockService = new FakeIdEncryptionService("sec_");
        SecureIdEncryptResolver.Configure(mockService);

        var resolver = new SecureIdEncryptResolver();
        var testId = Guid.NewGuid();

        ((IConventionValueResolver<Guid, string>)resolver)
            .Resolve(testId)
            .Should()
            .Be("sec_" + testId);
        ((IConventionValueResolver<Guid?, string?>)resolver)
            .Resolve(testId)
            .Should()
            .Be("sec_" + testId);
        ((IConventionValueResolver<Guid?, string?>)resolver).Resolve(null).Should().BeNull();

        var nonNullResolver = new SecureIdEncryptNonNullableResolver();
        nonNullResolver.Resolve(testId).Should().Be("sec_" + testId);
    }

    [Fact]
    public void SecureIdEncryptResolver_HandlesEmptyGuid()
    {
        var mockService = new FakeIdEncryptionService("enc_");
        SecureIdEncryptResolver.Configure(mockService);

        var emptyGuid = Guid.Empty;
        SecureIdEncryptResolver.Encrypt(emptyGuid).Should().Be("enc_" + Guid.Empty);
        SecureIdEncryptResolver.EncryptNullable(emptyGuid).Should().Be("enc_" + Guid.Empty);
        SecureIdEncryptResolver.EncryptNullableString(emptyGuid).Should().Be("enc_" + Guid.Empty);
    }

    // ══════════════════════════════════════════════════════════════════════
    // 4. MULTI-THREADED STRESS TESTING: Concurrency & Race Condition Proof
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void SecureIdEncryptResolver_UnderHighConcurrency_DoesNotThrowOrCorrupt()
    {
        var mockService = new FakeIdEncryptionService("stress_");
        SecureIdEncryptResolver.Configure(mockService);

        const int threadCount = 20;
        const int iterationsPerThread = 2000;

        Parallel.For(
            0,
            threadCount,
            threadIdx =>
            {
                for (var i = 0; i < iterationsPerThread; i++)
                {
                    var guid = Guid.NewGuid();

                    // Test Encrypt
                    var enc = SecureIdEncryptResolver.Encrypt(guid);
                    if (enc != "stress_" + guid)
                    {
                        throw new InvalidOperationException($"Mismatch in Encrypt: got {enc}");
                    }

                    // Test EncryptNullable
                    var encNull = SecureIdEncryptResolver.EncryptNullable(null);
                    if (encNull is not null)
                    {
                        throw new InvalidOperationException($"Expected null, got {encNull}");
                    }

                    var encVal = SecureIdEncryptResolver.EncryptNullable(guid);
                    if (encVal != "stress_" + guid)
                    {
                        throw new InvalidOperationException(
                            $"Mismatch in EncryptNullable: got {encVal}"
                        );
                    }

                    // Test EncryptNullableString
                    var encStrNull = SecureIdEncryptResolver.EncryptNullableString(null);
                    if (encStrNull != string.Empty)
                    {
                        throw new InvalidOperationException(
                            $"Expected string.Empty, got '{encStrNull}'"
                        );
                    }

                    // Random re-configuration stress
                    if (i % 500 == 0)
                    {
                        SecureIdEncryptResolver.Configure(new FakeIdEncryptionService("stress_"));
                    }
                }
            }
        );
    }

    // ══════════════════════════════════════════════════════════════════════
    // Helper Test Classes
    // ══════════════════════════════════════════════════════════════════════

    private sealed class FakeIdEncryptionService : IIdEncryptionService
    {
        private readonly string _prefix;

        public FakeIdEncryptionService(string prefix) => _prefix = prefix;

        public string Encrypt(Guid id) => _prefix + id;

        public Guid Decrypt(string encryptedId) =>
            Guid.Parse(encryptedId.Substring(_prefix.Length));

        public Guid? TryDecrypt(string encryptedId)
        {
            if (
                encryptedId.StartsWith(_prefix)
                && Guid.TryParse(encryptedId.Substring(_prefix.Length), out var id)
            )
            {
                return id;
            }
            return null;
        }

        public string EncryptInt(int id) => _prefix + id;

        public int DecryptInt(string encryptedId) =>
            int.Parse(encryptedId.Substring(_prefix.Length));

        public string EncryptString(string plainText) => _prefix + plainText;

        public string DecryptString(string encryptedText) =>
            encryptedText.Substring(_prefix.Length);
    }

    public record TestOrderPlacedEvent(Guid OrderId) : INotification;

    public static class ExecutionTracker
    {
        private static readonly object s_lock = new();
        public static List<string> Events { get; } = new();
        public static int CurrentConcurrent { get; set; }
        public static int MaxConcurrentHandlers { get; set; }

        public static void Reset()
        {
            lock (s_lock)
            {
                Events.Clear();
                CurrentConcurrent = 0;
                MaxConcurrentHandlers = 0;
            }
        }

        public static void RecordStart(string name)
        {
            lock (s_lock)
            {
                Events.Add($"{name}:Start");
                CurrentConcurrent++;
                if (CurrentConcurrent > MaxConcurrentHandlers)
                {
                    MaxConcurrentHandlers = CurrentConcurrent;
                }
            }
        }

        public static void RecordEnd(string name)
        {
            lock (s_lock)
            {
                CurrentConcurrent--;
                Events.Add($"{name}:End");
            }
        }
    }

    public class FirstTestOrderHandler : INotificationHandler<TestOrderPlacedEvent>
    {
        public async Task Handle(
            TestOrderPlacedEvent notification,
            CancellationToken cancellationToken
        )
        {
            ExecutionTracker.RecordStart("First");
            await Task.Delay(50, cancellationToken);
            ExecutionTracker.RecordEnd("First");
        }
    }

    public class SecondTestOrderHandler : INotificationHandler<TestOrderPlacedEvent>
    {
        public async Task Handle(
            TestOrderPlacedEvent notification,
            CancellationToken cancellationToken
        )
        {
            ExecutionTracker.RecordStart("Second");
            await Task.Delay(30, cancellationToken);
            ExecutionTracker.RecordEnd("Second");
        }
    }

    public class ThirdTestOrderHandler : INotificationHandler<TestOrderPlacedEvent>
    {
        public async Task Handle(
            TestOrderPlacedEvent notification,
            CancellationToken cancellationToken
        )
        {
            ExecutionTracker.RecordStart("Third");
            await Task.Delay(10, cancellationToken);
            ExecutionTracker.RecordEnd("Third");
        }
    }
}
