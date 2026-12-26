using AstraFlow.Assertions;
using AstraFlow.Mapper.Conventions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Mapping.Resolvers;

namespace Core.Application.Tests;

public sealed partial class AstraFlowConcurrencyAndMappingTests
{
    // ══════════════════════════════════════════════════════════════════════
    // 3. SECURE ID ENCRYPT RESOLVER: Static Delegates & Edge Cases
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void SecureIdEncryptResolver_WhenUnconfigured_FailsClosed()
    {
        var field = typeof(SecureIdEncryptResolver).GetField(
            "s_encryptionService",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic
        )!;
        var previous = field.GetValue(null);
        try
        {
            field.SetValue(null, null);

            var testId = Guid.Parse("11111111-2222-3333-4444-555555555555");

            Action encrypt = () => SecureIdEncryptResolver.Encrypt(testId);
            encrypt.Should().Throw<InvalidOperationException>();

            Action encryptNullable = () => SecureIdEncryptResolver.EncryptNullable(testId);
            encryptNullable.Should().Throw<InvalidOperationException>();

            SecureIdEncryptResolver.EncryptNullable(null).Should().BeNull();

            Action encryptNullableString = () =>
                SecureIdEncryptResolver.EncryptNullableString(testId);
            encryptNullableString.Should().Throw<InvalidOperationException>();

            SecureIdEncryptResolver.EncryptNullableString(null).Should().Be(string.Empty);

            Action configureNull = () => SecureIdEncryptResolver.Configure(null!);
            configureNull.Should().Throw<ArgumentNullException>();
        }
        finally
        {
            field.SetValue(null, previous);
        }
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
