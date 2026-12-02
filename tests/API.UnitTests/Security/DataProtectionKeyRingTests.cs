using System.Security.Claims;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
using API.Extensions;
using AstraFlow.Assertions;
using Core.Application.Settings;
using Core.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using StackExchange.Redis;

namespace API.UnitTests.Security;

/// <summary>
/// Verifies multi-replica Data Protection key-ring sharing, AES-256-GCM XML encryption, key rotation,
/// tamper rejection, XXE defense, and fail-closed startup configuration checks.
/// </summary>
public sealed class DataProtectionKeyRingTests
{
    [Fact]
    public void TwoReplicasSharingRedisKeyRing_ProtectAndUnprotectOidcConsentAndSessionCookies()
    {
        var sharedList = new List<RedisValue>();
        var redis = CreateMockRedis(sharedList, out var capturedKey);
        var masterKey = CreateRandomKeyString();

        using var replicaA = BuildDataProtectionProvider(
            Environments.Production,
            redis,
            new Dictionary<string, string?>
            {
                ["Cache:Mode"] = "Redis",
                ["Cache:InstanceName"] = "SCRIPE:",
                ["DataProtection:EncryptionKey"] = masterKey,
                ["DataProtection:RedisKey"] = "dataprotection:keys",
            }
        );

        using var replicaB = BuildDataProtectionProvider(
            Environments.Production,
            redis,
            new Dictionary<string, string?>
            {
                ["Cache:Mode"] = "Redis",
                ["Cache:InstanceName"] = "SCRIPE:",
                ["DataProtection:EncryptionKey"] = masterKey,
                ["DataProtection:RedisKey"] = "dataprotection:keys",
            }
        );

        var consentProtectorA = replicaA
            .GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("OidcConsent.Ticket");
        var protectedConsent = consentProtectorA.Protect("consent:client-1:openid profile");

        var cookieFormatA = new TicketDataFormat(
            replicaA
                .GetRequiredService<IDataProtectionProvider>()
                .CreateProtector(
                    "Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationMiddleware",
                    "OidcSession",
                    "v2"
                )
        );
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-42")], "OidcSession")
        );
        var protectedCookie = cookieFormatA.Protect(
            new AuthenticationTicket(principal, "OidcSession")
        );

        capturedKey().Should().Be("SCRIPE:dataprotection:keys");
        sharedList.Count.Should().BeGreaterThan(0);

        foreach (var rawXml in sharedList)
        {
            var xml = (string)rawXml!;
            xml.ToLowerInvariant().Should().NotContain("<masterkey");
            xml.Should().Contain("AuthenticatedXmlDecryptor");
            xml.Should().Contain("alg=\"A256GCM\"");
        }

        var consentProtectorB = replicaB
            .GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("OidcConsent.Ticket");
        consentProtectorB
            .Unprotect(protectedConsent)
            .Should()
            .Be("consent:client-1:openid profile");

        var cookieFormatB = new TicketDataFormat(
            replicaB
                .GetRequiredService<IDataProtectionProvider>()
                .CreateProtector(
                    "Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationMiddleware",
                    "OidcSession",
                    "v2"
                )
        );
        var roundTrippedTicket = cookieFormatB.Unprotect(protectedCookie);
        roundTrippedTicket.Should().NotBeNull();
        roundTrippedTicket!.AuthenticationScheme.Should().Be("OidcSession");
        roundTrippedTicket
            .Principal.FindFirstValue(ClaimTypes.NameIdentifier)
            .Should()
            .Be("user-42");
    }

    [Fact]
    public void RotatedPreviousEncryptionKey_DecryptsExistingKeyRingEntriesAndRejectsTampering()
    {
        var sharedList = new List<RedisValue>();
        var redis = CreateMockRedis(sharedList, out _);
        var keyV1 = CreateRandomKeyString();
        var keyV2 = CreateRandomKeyString();

        string protectedPayload;
        using (
            var replicaV1 = BuildDataProtectionProvider(
                Environments.Production,
                redis,
                new Dictionary<string, string?>
                {
                    ["Cache:Mode"] = "Redis",
                    ["DataProtection:EncryptionKey"] = keyV1,
                }
            )
        )
        {
            protectedPayload = replicaV1
                .GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("OidcConsent.Ticket")
                .Protect("rotated-consent-payload");
        }

        using var replicaV2WithHistory = BuildDataProtectionProvider(
            Environments.Production,
            redis,
            new Dictionary<string, string?>
            {
                ["Cache:Mode"] = "Redis",
                ["DataProtection:EncryptionKey"] = keyV2,
                ["DataProtection:PreviousEncryptionKeys:0"] = keyV1,
            }
        );

        var unprotected = replicaV2WithHistory
            .GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("OidcConsent.Ticket")
            .Unprotect(protectedPayload);
        unprotected.Should().Be("rotated-consent-payload");

        var keyMaterialWithoutHistory = DataProtectionKeyMaterial.Create(
            new DataProtectionSettings { EncryptionKey = keyV2 },
            fallbackIdEncryptionKey: null,
            allowNonProductionDefaults: false
        );
        var decryptorWithoutHistory = new AuthenticatedXmlDecryptor(keyMaterialWithoutHistory);
        var firstEncryptedSecret = XElement
            .Parse((string)sharedList[0]!)
            .Descendants("value")
            .First();

        Action decryptWrongKey = () => decryptorWithoutHistory.Decrypt(firstEncryptedSecret);
        decryptWrongKey.Should().Throw<CryptographicException>();

        var validKeyMaterial = replicaV2WithHistory.GetRequiredService<DataProtectionKeyMaterial>();
        var validDecryptor = new AuthenticatedXmlDecryptor(validKeyMaterial);
        var tampered = new XElement(firstEncryptedSecret);
        var originalCiphertext = Convert.FromBase64String(tampered.Element("ciphertext")!.Value);
        originalCiphertext[0] ^= 0xFF;
        tampered.Element("ciphertext")!.Value = Convert.ToBase64String(originalCiphertext);

        Action decryptTampered = () => validDecryptor.Decrypt(tampered);
        decryptTampered.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void RedisRepository_ProhibitsDtdProcessingOnUntrustedXmlEntries()
    {
        var poisonedList = new List<RedisValue>
        {
            "<!DOCTYPE foo [<!ENTITY xxe SYSTEM \"file:///etc/passwd\">]><key>&xxe;</key>",
        };
        var redis = CreateMockRedis(poisonedList, out _);
        var repository = new RedisDataProtectionXmlRepository(redis, "SCRIPE:dataprotection:keys");

        Action readPoisoned = () => repository.GetAllElements();
        readPoisoned.Should().Throw<XmlException>();
    }

    [Theory]
    [InlineData("short-key")]
    [InlineData("change-this-in-production-with-a-real-secret-32chars")]
    [InlineData("your-32-character-secret-key-here!")]
    [InlineData("SCRIPE_DEV_INTERNAL_KEY_not_for_production")]
    public void AddScripeDataProtection_FailsClosedInProduction_WhenKeyIsWeakOrPlaceholder(
        string badKey
    )
    {
        var services = new ServiceCollection();
        var config = BuildConfig(
            new Dictionary<string, string?>
            {
                ["Cache:Mode"] = "Redis",
                ["DataProtection:EncryptionKey"] = badKey,
            }
        );

        Action act = () =>
            services.AddScripeDataProtection(
                config,
                CreateHostEnvironment(Environments.Production)
            );
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void AddScripeDataProtection_FailsClosedInProduction_WhenNoPersistentRepositoryConfigured()
    {
        var services = new ServiceCollection();
        var config = BuildConfig(
            new Dictionary<string, string?>
            {
                ["Cache:Mode"] = "Memory",
                ["DataProtection:EncryptionKey"] = CreateRandomKeyString(),
            }
        );

        Action act = () =>
            services.AddScripeDataProtection(
                config,
                CreateHostEnvironment(Environments.Production)
            );
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void AddScripeDataProtection_SupportsIdEncryptionFallbackWithEncryptedKeyDirectory()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"scripe-dp-{Guid.NewGuid():N}");
        try
        {
            using var provider = BuildDataProtectionProvider(
                Environments.Production,
                redis: null,
                new Dictionary<string, string?>
                {
                    ["Cache:Mode"] = "Memory",
                    ["IdEncryption:Key"] = CreateRandomKeyString(),
                    ["DataProtection:KeyDirectory"] = tempDir,
                }
            );

            var payload = provider
                .GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("OidcConsent.Ticket")
                .Protect("file-backed-payload");

            payload.Should().NotBeNullOrWhiteSpace();
            var keyFiles = Directory.GetFiles(tempDir, "*.xml");
            keyFiles.Length.Should().BeGreaterThan(0);
            File.ReadAllText(keyFiles[0]).ToLowerInvariant().Should().NotContain("<masterkey");
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    private static ServiceProvider BuildDataProtectionProvider(
        string environmentName,
        IConnectionMultiplexer? redis,
        Dictionary<string, string?> values
    )
    {
        var services = new ServiceCollection();
        services.AddLogging();
        if (redis is not null)
            services.AddSingleton(redis);

        var config = BuildConfig(values);
        services.AddScripeDataProtection(config, CreateHostEnvironment(environmentName));
        var provider = services.BuildServiceProvider();
        _ = provider
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<KeyManagementOptions>>()
            .Value;
        return provider;
    }

    private static IConfiguration BuildConfig(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static IHostEnvironment CreateHostEnvironment(string environmentName) =>
        new TestHostEnvironment { EnvironmentName = environmentName };

    private static string CreateRandomKeyString() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static IConnectionMultiplexer CreateMockRedis(
        List<RedisValue> backingList,
        out Func<string?> lastKey
    )
    {
        string? observedKey = null;
        var db = Substitute.For<IDatabase>();
        db.ListRange(Arg.Any<RedisKey>(), Arg.Any<long>(), Arg.Any<long>(), Arg.Any<CommandFlags>())
            .Returns(call =>
            {
                observedKey = call.ArgAt<RedisKey>(0);
                return backingList.ToArray();
            });
        db.ListRightPush(
                Arg.Any<RedisKey>(),
                Arg.Any<RedisValue>(),
                Arg.Any<When>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(call =>
            {
                observedKey = call.ArgAt<RedisKey>(0);
                backingList.Add(call.ArgAt<RedisValue>(1));
                return backingList.Count;
            });

        var mux = Substitute.For<IConnectionMultiplexer>();
        mux.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(db);
        lastKey = () => observedKey;
        return mux;
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "API";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
