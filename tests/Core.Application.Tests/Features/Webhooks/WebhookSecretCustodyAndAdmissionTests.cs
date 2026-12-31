using System.Security.Cryptography;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Features.Webhooks.Queries;
using Core.Application.Localization;
using Core.Application.Services;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Authorization;

namespace Core.Application.Tests.Features.Webhooks;

public sealed class WebhookSecretCustodyAndAdmissionTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private const string ValidMasterKey = "prod-grade-webhook-master-key-minimum-32-chars!!";

    [Fact]
    public void AesGcmProtectorProduces88CharEnvelopeFor32ByteHexAndBindsTenantAad()
    {
        var protector = CreateProtector(ValidMasterKey, Environments.Production);
        var rawSecret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

        var encrypted1 = protector.Protect(rawSecret, TenantA);
        var encrypted2 = protector.Protect(rawSecret, TenantA);

        encrypted1.Should().StartWith("enc:");
        encrypted1.Length.Should().Be(88);
        encrypted1.Should().NotBe(encrypted2);

        protector.TryUnprotect(encrypted1, TenantA, out var decrypted).Should().BeTrue();
        decrypted.Should().Be(rawSecret);

        // Tenant swap or platform-context mismatch must fail AEAD tag check.
        protector.TryUnprotect(encrypted1, TenantB, out _).Should().BeFalse();
        protector.TryUnprotect(encrypted1, null, out _).Should().BeFalse();

        // Tampered envelope must fail closed.
        var tamperedChars = encrypted1.ToCharArray();
        tamperedChars[^2] = tamperedChars[^2] == 'A' ? 'B' : 'A';
        var tampered = new string(tamperedChars);
        protector.TryUnprotect(tampered, TenantA, out _).Should().BeFalse();
        Assert.Throws<CryptographicException>(() => protector.Unprotect(tampered, TenantA));
    }

    [Fact]
    public void AesGcmProtectorSupportsLegacy64HexOnlyAndAllowsKeyRotation()
    {
        var protector = CreateProtector(ValidMasterKey, Environments.Production);
        var legacyHex = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

        protector.TryUnprotect(legacyHex, TenantA, out var recoveredLegacy).Should().BeTrue();
        recoveredLegacy.Should().Be(legacyHex);

        // Arbitrary unencrypted strings and sentinel must be rejected.
        protector.TryUnprotect("not-a-valid-64-hex-secret", TenantA, out _).Should().BeFalse();
        protector.TryUnprotect(WebhookSecretMask.RedactedSentinel, TenantA, out _).Should().BeFalse();

        // Key rotation via DataProtectionKeyMaterial: new key encrypts while old key still decrypts.
        var oldMaterial = DataProtectionKeyMaterial.Create(
            new DataProtectionSettings
            {
                ApplicationName = "SCRIPE",
                EncryptionKey = "legacy-key-1-must-be-at-least-32-characters-long!",
            },
            null,
            false
        );
        var oldProtector = new AesGcmWebhookSecretProtector(null, null, oldMaterial);
        var oldCipher = oldProtector.Protect(legacyHex, TenantA);

        var rotatedMaterial = DataProtectionKeyMaterial.Create(
            new DataProtectionSettings
            {
                ApplicationName = "SCRIPE",
                EncryptionKey = "rotated-key-2-must-be-at-least-32-characters-long",
                PreviousEncryptionKeys = ["legacy-key-1-must-be-at-least-32-characters-long!"],
            },
            null,
            false
        );
        var rotatedProtector = new AesGcmWebhookSecretProtector(null, null, rotatedMaterial);

        rotatedProtector.TryUnprotect(oldCipher, TenantA, out var rotatedDecrypted).Should().BeTrue();
        rotatedDecrypted.Should().Be(legacyHex);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short-key")]
    [InlineData("change-this-placeholder-encryption-key-32-chars")]
    public void AesGcmProtectorFailsClosedInProductionWhenKeyIsMissingOrWeak(string? badKey)
    {
        var protector = CreateProtector(badKey, Environments.Production);
        var rawSecret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

        Assert.Throws<InvalidOperationException>(() => protector.ValidateConfiguration());
        Assert.Throws<InvalidOperationException>(() => protector.Protect(rawSecret, TenantA));
    }

    [Fact]
    public async Task CreateGetAndRotateMaintainAtRestEncryptionAndRedactedGetReads()
    {
        var protector = CreateProtector(ValidMasterKey, Environments.Production);
        var repo = Substitute.For<IWebhookRepository>();
        WebhookSubscription? persisted = null;
        repo.AddAsync(Arg.Any<WebhookSubscription>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                persisted = ci.Arg<WebhookSubscription>();
                return Task.FromResult(persisted);
            });
        repo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => persisted);
        repo.GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<WebhookSubscription>(), 0));

        var uow = Substitute.For<IUnitOfWork>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(TenantA, "Integrations.Webhooks.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(5);

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        idEnc
            .TryDecrypt(Arg.Any<string>())
            .Returns(_ => persisted?.Id);

        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var registry = new WebhookEventRegistry();
        registry.Register("customer_account.created", "Billing", "Created");

        var createLogger = new RecordingLogger<CreateWebhookSubscriptionCommandHandler>();
        var createHandler = new CreateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            caller,
            idEnc,
            features,
            createLogger,
            registry,
            protector
        );

        var created = await createHandler.Handle(
            new CreateWebhookSubscriptionCommand(
                "https://hooks.partner.example/endpoint?token=do-not-log",
                "Partner callback",
                ["customer_account.created"]
            ),
            CancellationToken.None
        );

        created.IsSuccess.Should().BeTrue();
        persisted.Should().NotBeNull();
        persisted!.Secret.Should().StartWith("enc:");
        persisted.Secret.Length.Should().Be(88);
        created.Value!.Secret.Length.Should().Be(64);
        created.Value.Secret.Should().NotBe(persisted.Secret);
        protector.Unprotect(persisted.Secret, TenantA).Should().Be(created.Value.Secret);
        createLogger.Entries.Should().AllSatisfy(msg => msg.Should().NotContain("do-not-log"));
        createLogger.Entries.Should().Contain(msg => msg.Contains("hooks.partner.example", StringComparison.Ordinal));

        // GET /webhooks/{id} must return the fixed sentinel without exposing ciphertext or slicing.
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        var getHandler = new GetWebhookSubscriptionByIdQueryHandler(repo, idEnc, caller, localizer);
        var fetched = await getHandler.Handle(
            new GetWebhookSubscriptionByIdQuery(created.Value.Id),
            CancellationToken.None
        );

        fetched.IsSuccess.Should().BeTrue();
        fetched.Value!.Secret.Should().Be(WebhookSecretMask.RedactedSentinel);
        fetched.Value.Secret.Should().NotContain(persisted.Secret[^8..]);

        // Rotate keeps encrypted PreviousSecret <= 128 chars, writes new encrypted Secret, returns new one-time plaintext.
        var rotateHandler = new RotateWebhookSecretCommandHandler(
            repo,
            uow,
            idEnc,
            caller,
            localizer,
            Substitute.For<ILogger<RotateWebhookSecretCommandHandler>>(),
            protector
        );
        var previousCipher = persisted.Secret;
        var rotated = await rotateHandler.Handle(
            new RotateWebhookSecretCommand(created.Value.Id),
            CancellationToken.None
        );

        rotated.IsSuccess.Should().BeTrue();
        persisted.PreviousSecret.Should().Be(previousCipher);
        persisted.PreviousSecretExpiresAt.Should().NotBeNull();
        persisted.Secret.Should().StartWith("enc:");
        persisted.Secret.Length.Should().Be(88);
        rotated.Value!.Secret.Length.Should().Be(64);
        rotated.Value.Secret.Should().NotBe(created.Value.Secret);
        protector.Unprotect(persisted.Secret, TenantA).Should().Be(rotated.Value.Secret);
    }

    [Fact]
    public async Task HandlersRejectUnknownScopeTenantWildcardUnregisteredEventsAndCorruptQuota()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(TenantA, "Integrations.Webhooks.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(5);
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        var subId = Guid.NewGuid();
        idEnc.TryDecrypt("enc_sub").Returns(subId);
        repo.GetByIdAsync(subId, Arg.Any<CancellationToken>())
            .Returns(
                new WebhookSubscription
                {
                    Id = subId,
                    TenantId = TenantA,
                    Scope = WebhookScope.TenantOnly,
                    Url = "https://hooks.partner.example/endpoint",
                    Events = ["user.created"],
                    Secret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),
                }
            );

        var registry = new WebhookEventRegistry();
        registry.Register("user.created", "User", "User created");

        var tenantCaller = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var createHandler = new CreateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            tenantCaller,
            idEnc,
            features,
            Substitute.For<ILogger<CreateWebhookSubscriptionCommandHandler>>(),
            registry
        );

        var badScope = await createHandler.Handle(
            new CreateWebhookSubscriptionCommand(
                "https://hooks.partner.example/endpoint",
                null,
                ["user.created"],
                Scope: "enterprise_unvalidated"
            ),
            CancellationToken.None
        );
        badScope.IsFailure.Should().BeTrue();
        badScope.Error.Code.Should().Be("Webhook.InvalidScope");

        var wildcardByTenant = await createHandler.Handle(
            new CreateWebhookSubscriptionCommand(
                "https://hooks.partner.example/endpoint",
                null,
                ["*"],
                Scope: "tenant_only"
            ),
            CancellationToken.None
        );
        wildcardByTenant.IsFailure.Should().BeTrue();
        wildcardByTenant.Error.Code.Should().Be("Webhook.WildcardForbidden");

        var unknownEvent = await createHandler.Handle(
            new CreateWebhookSubscriptionCommand(
                "https://hooks.partner.example/endpoint",
                null,
                ["fabricated.event"],
                Scope: "tenant_only"
            ),
            CancellationToken.None
        );
        unknownEvent.IsFailure.Should().BeTrue();
        unknownEvent.Error.Code.Should().Be("Webhook.InvalidEvent");

        // Update also rejects unknown scope & unregistered events.
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        var updateHandler = new UpdateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            idEnc,
            tenantCaller,
            localizer,
            registry
        );
        var badUpdateScope = await updateHandler.Handle(
            new UpdateWebhookSubscriptionCommand(
                "enc_sub",
                null,
                null,
                null,
                Scope: "nonexistent_scope",
                null,
                null
            ),
            CancellationToken.None
        );
        badUpdateScope.IsFailure.Should().BeTrue();
        badUpdateScope.Error.Code.Should().Be("Webhook.InvalidScope");

        // Corrupt quota < -1 fails closed instead of treating as unlimited.
        features
            .GetLimitAsync(TenantA, "Integrations.Webhooks.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-2);
        var corruptQuota = await createHandler.Handle(
            new CreateWebhookSubscriptionCommand(
                "https://hooks.partner.example/endpoint",
                null,
                ["user.created"],
                Scope: "tenant_only"
            ),
            CancellationToken.None
        );
        corruptQuota.IsFailure.Should().BeTrue();
        corruptQuota.Error.Code.Should().Be("Webhook.QuotaUnavailable");

        // Platform protected user on platform_only CAN subscribe to '*'.
        var platformCaller = FakeCurrentUser.SystemProtectedUser();
        var platformCreate = new CreateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            platformCaller,
            idEnc,
            features,
            Substitute.For<ILogger<CreateWebhookSubscriptionCommandHandler>>(),
            registry
        );
        var platformWildcard = await platformCreate.Handle(
            new CreateWebhookSubscriptionCommand(
                "https://hooks.partner.example/platform",
                null,
                ["*"],
                Scope: "platform_only"
            ),
            CancellationToken.None
        );
        platformWildcard.IsSuccess.Should().BeTrue();
    }

    private static AesGcmWebhookSecretProtector CreateProtector(
        string? masterKey,
        string environmentName
    )
    {
        var values = new Dictionary<string, string?>();
        if (masterKey is not null)
        {
            values["Webhooks:SecretEncryptionKey"] = masterKey;
        }

        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(environmentName);
        return new AesGcmWebhookSecretProtector(config, env);
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Entries.Add(formatter(state, exception));
    }
}
