using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Security;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Features.Webhooks;
using Core.Application.Security;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Security;
using Core.Infrastructure.Services;
using Integrations.Infrastructure;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Core.Application.Tests.Services;

public sealed class WebhookDeliveryAndRedactionTests
{
    private static readonly Guid TenantId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid OtherTenantId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private const string MasterKey = "webhook-delivery-test-master-key-minimum-32-chars!";

    [Fact]
    public async Task DeliverAsyncDecryptsSecretsAndEmitsDualSignatureDuringActiveRotationGrace()
    {
        var protector = CreateProtector(MasterKey);
        var oldPlain = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var newPlain = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var sub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Url = "https://1.1.1.1/webhooks",
            Secret = protector.Protect(newPlain, TenantId),
            PreviousSecret = protector.Protect(oldPlain, TenantId),
            PreviousSecretExpiresAt = DateTime.UtcNow.AddHours(12),
        };

        var capturedHandler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"ok\":true}", Encoding.UTF8, "application/json"),
        });
        var factory = Substitute.For<IHttpClientFactory>();
        factory
            .CreateClient("WebhookDelivery")
            .Returns(_ => new HttpClient(capturedHandler, disposeHandler: false));

        var engine = new WebhookDeliveryEngine(
            factory,
            Substitute.For<ILogger<WebhookDeliveryEngine>>(),
            MsOptions.Create(new BrandingSettings()),
            protector
        );

        const string body = "{\"event\":\"user.created\"}";
        var log = await engine.DeliverAsync(
            sub,
            "user.created",
            body,
            Guid.NewGuid(),
            1,
            TenantId,
            CancellationToken.None
        );

        log.IsSuccess.Should().BeTrue();
        capturedHandler.LastSignatureHeader.Should().NotBeNullOrWhiteSpace();
        capturedHandler.LastTimestampHeader.Should().NotBeNullOrWhiteSpace();

        var sigParts = capturedHandler.LastSignatureHeader!.Split(',');
        sigParts.Length.Should().Be(2);

        var signedBytes = Encoding.UTF8.GetBytes($"{capturedHandler.LastTimestampHeader}.{body}");
        var expectedNew =
            $"sha256={Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(newPlain), signedBytes))}";
        var expectedOld =
            $"sha256={Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(oldPlain), signedBytes))}";
        sigParts[0].Should().Be(expectedNew);
        sigParts[1].Should().Be(expectedOld);

        // Once rotation grace expires, ONLY single signature must be emitted.
        sub.PreviousSecretExpiresAt = DateTime.UtcNow.AddSeconds(-5);
        await engine.DeliverAsync(
            sub,
            "user.created",
            body,
            Guid.NewGuid(),
            2,
            TenantId,
            CancellationToken.None
        );
        capturedHandler.LastSignatureHeader!.Split(',').Length.Should().Be(1);
        capturedHandler.LastSignatureHeader.Should().StartWith("sha256=");
    }

    [Fact]
    public async Task DeliverAsyncFailsClosedOnTamperedOrCrossTenantEncryptedSecretAndParses429RetryAfter()
    {
        var protector = CreateProtector(MasterKey);
        var plain = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var wrongTenantCipher = protector.Protect(plain, OtherTenantId);

        var handler = new RecordingHttpHandler(_ =>
        {
            var resp = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            resp.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(
                TimeSpan.FromSeconds(45)
            );
            return resp;
        });
        var factory = Substitute.For<IHttpClientFactory>();
        factory
            .CreateClient("WebhookDelivery")
            .Returns(_ => new HttpClient(handler, disposeHandler: false));

        var engine = new WebhookDeliveryEngine(
            factory,
            Substitute.For<ILogger<WebhookDeliveryEngine>>(),
            MsOptions.Create(new BrandingSettings()),
            protector
        );

        var badSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Url = "https://1.1.1.1/webhooks",
            Secret = wrongTenantCipher,
        };

        var badResult = await engine.DeliverAsync(
            badSub,
            "user.created",
            "{}",
            Guid.NewGuid(),
            1,
            TenantId,
            CancellationToken.None
        );
        badResult.IsSuccess.Should().BeFalse();
        badResult.ErrorMessage.Should().Contain("custody");
        handler.CallCount.Should().Be(0);

        // Valid secret + 429 Retry-After populates NextRetryAt around +45s.
        var validSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Url = "https://1.1.1.1/webhooks",
            Secret = protector.Protect(plain, TenantId),
        };
        var beforeUtc = DateTime.UtcNow;
        var throttledLog = await engine.DeliverAsync(
            validSub,
            "user.created",
            "{}",
            Guid.NewGuid(),
            1,
            TenantId,
            CancellationToken.None
        );
        throttledLog.HttpStatusCode.Should().Be(429);
        throttledLog.RetryAfterHint.Should().Be(TimeSpan.FromSeconds(45));
        throttledLog.NextRetryAt.Should().NotBeNull();
        throttledLog.NextRetryAt!.Value.Should().BeAfter(beforeUtc.AddSeconds(35));

        // Connect-time SSRF HttpRequestException normalizes to "URL blocked:" for attempt-1 dead-lettering.
        var connectSsrfHandler = new RecordingHttpHandler(_ =>
            throw new HttpRequestException(
                "Outbound HTTP connection to private or reserved host 'evil.example' is blocked by SSRF policy."
            )
        );
        var ssrfFactory = Substitute.For<IHttpClientFactory>();
        ssrfFactory
            .CreateClient("WebhookDelivery")
            .Returns(_ => new HttpClient(connectSsrfHandler, disposeHandler: false));
        var ssrfEngine = new WebhookDeliveryEngine(
            ssrfFactory,
            Substitute.For<ILogger<WebhookDeliveryEngine>>(),
            MsOptions.Create(new BrandingSettings()),
            protector
        );
        var connectBlocked = await ssrfEngine.DeliverAsync(
            validSub,
            "user.created",
            "{}",
            Guid.NewGuid(),
            1,
            TenantId,
            CancellationToken.None
        );
        connectBlocked.IsSuccess.Should().BeFalse();
        connectBlocked.ErrorMessage.Should().StartWith("URL blocked");
    }

    [Fact]
    public async Task DeliverAsyncLogsHostOnlyOnSsrfAndTruncatesLargePayloadsToValidJson()
    {
        var protector = CreateProtector(MasterKey);
        var logger = new RecordingLogger<WebhookDeliveryEngine>();
        var factory = Substitute.For<IHttpClientFactory>();
        var engine = new WebhookDeliveryEngine(
            factory,
            logger,
            MsOptions.Create(new BrandingSettings()),
            protector
        );

        var ssrfSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Url = "https://127.0.0.1/callback?access_token=top_secret_token_xyz",
            Secret = protector.Protect(
                Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),
                TenantId
            ),
        };

        var blocked = await engine.DeliverAsync(
            ssrfSub,
            "user.created",
            "{}",
            Guid.NewGuid(),
            1,
            TenantId,
            CancellationToken.None
        );
        blocked.IsSuccess.Should().BeFalse();
        logger.Entries.Should().AllSatisfy(msg => msg.Should().NotContain("top_secret_token_xyz"));

        // Oversized >64KB payload must always truncate into parseable JSON <= 65536 bytes.
        var truncateSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Url = "https://1.1.1.1/webhooks",
            Secret = protector.Protect(
                Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),
                TenantId
            ),
        };
        factory
            .CreateClient("WebhookDelivery")
            .Returns(_ => new HttpClient(
                new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)),
                disposeHandler: false
            ));

        var hugePayload = JsonSerializer.Serialize(
            new
            {
                @event = "order.created",
                tenantId = TenantId.ToString(),
                resultId = "res_42",
                largeBlob = new string('x', 120_000),
            }
        );
        var delivered = await engine.DeliverAsync(
            truncateSub,
            "order.created",
            hugePayload,
            Guid.NewGuid(),
            1,
            TenantId,
            CancellationToken.None
        );
        delivered.IsSuccess.Should().BeTrue();
        Encoding.UTF8.GetByteCount(delivered.PayloadJson).Should().BeLessThanOrEqualTo(65_536);

        using var parsed = JsonDocument.Parse(delivered.PayloadJson);
        parsed.RootElement.GetProperty("payload_truncated").GetBoolean().Should().BeTrue();
        parsed.RootElement.GetProperty("event").GetString().Should().Be("order.created");
        parsed.RootElement.GetProperty("resultId").GetString().Should().Be("res_42");
    }

    [Fact]
    public async Task DispatchBehaviorRedactsAnnotatedAndSensitiveFieldsAndNeverDumpsComplexDtos()
    {
        var command = new SensitiveSampleCommand(
            DisplayName: "Acme Club",
            Password: "Password!123",
            EncryptedApiKey: "ak_live_raw_secret",
            RedactedAuditNote: "audit-hidden",
            AnnotatedSensitive: "pii-license-99",
            AnnotatedRedact: "redact-me",
            Nested: new NestedCredentialMetadata("Stripe Live", "sk_live_nested_hidden")
        );
        var complexResult = Result.Success(
            new CreatedDtoWithSecret("sub_990", "whsec_do_not_dump_full_dto")
        );

        var webhookService = Substitute.For<IWebhookService>();
        object? capturedPayload = null;
        webhookService
            .DispatchAsync(
                Arg.Any<string>(),
                Arg.Any<object>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                capturedPayload = ci.ArgAt<object>(1);
                return Task.CompletedTask;
            });

        using var sp = new ServiceCollection().AddSingleton(webhookService).BuildServiceProvider();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.TenantId.Returns(TenantId);

        var behavior = new WebhookDispatchBehavior<
            SensitiveSampleCommand,
            Result<CreatedDtoWithSecret>
        >(
            sp,
            currentUser,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<
                ILogger<WebhookDispatchBehavior<SensitiveSampleCommand, Result<CreatedDtoWithSecret>>>
            >()
        );

        await behavior.Handle(
            command,
            () => Task.FromResult(complexResult),
            CancellationToken.None
        );

        capturedPayload.Should().BeOfType<Dictionary<string, object?>>();
        var payload = (Dictionary<string, object?>)capturedPayload!;
        var json = JsonSerializer.Serialize(payload);
        json.Should().Contain("Acme Club");
        json.Should().Contain("Stripe Live");
        payload["resultId"].Should().Be("sub_990");
        json.Should().NotContain("Password!123");
        json.Should().NotContain("ak_live_raw_secret");
        json.Should().NotContain("audit-hidden");
        json.Should().NotContain("pii-license-99");
        json.Should().NotContain("redact-me");
        json.Should().NotContain("sk_live_nested_hidden");
        json.Should().NotContain("whsec_do_not_dump_full_dto");
    }

    [Fact]
    public async Task WebhookServiceDeferredDispatchQueuesDurableRetryAndResolvesIWebhookUnitOfWork()
    {
        var sub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Scope = WebhookScope.TenantOnly,
            Url = "https://hooks.partner.example/deliver?secret=never_log_me",
            Events = ["user.created"],
            MaxRetries = 3,
            IsActive = true,
        };

        var repo = Substitute.For<IWebhookRepository>();
        repo.GetActiveByEventAsync("user.created", Arg.Any<CancellationToken>())
            .Returns([sub]);
        WebhookDeliveryLog? addedLog = null;
        repo.AddDeliveryLogAsync(Arg.Any<WebhookDeliveryLog>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                addedLog = ci.Arg<WebhookDeliveryLog>();
                return Task.CompletedTask;
            });

        var webhookUow = Substitute.For<IWebhookUnitOfWork>();
        var ambientUow = Substitute.For<IUnitOfWork>();
        var sp = new ServiceCollection()
            .AddScoped(_ => repo)
            .AddScoped<IWebhookUnitOfWork>(_ => webhookUow)
            .AddScoped<IUnitOfWork>(_ => ambientUow)
            .BuildServiceProvider();

        var scopeFactory = sp.GetRequiredService<IServiceScopeFactory>();
        var engine = Substitute.For<IWebhookDeliveryEngine>();
        var env = Substitute.For<IHostEnvironment>();
        var logger = new RecordingLogger<WebhookService>();
        var service = new WebhookService(
            scopeFactory,
            engine,
            env,
            logger,
            MsOptions.Create(new WebhookDispatchOptions { DeferCommandDeliveryToBackground = true })
        );

        await service.DispatchAsync(
            "user.created",
            new { userId = "u_1" },
            TenantId,
            CancellationToken.None
        );

        await engine.DidNotReceiveWithAnyArgs().DeliverAsync(
            default!,
            default!,
            default!,
            default,
            default,
            default,
            default
        );
        addedLog.Should().NotBeNull();
        addedLog!.Status.Should().Be(DeliveryStatus.Retrying);
        addedLog.AttemptNumber.Should().Be(0);
        addedLog.MaxAttempts.Should().Be(4);
        await webhookUow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await ambientUow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        logger.Entries.Should().AllSatisfy(m => m.Should().NotContain("never_log_me"));
        logger.Entries.Should().Contain(m => m.Contains("hooks.partner.example", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WebhookUnitOfWorkFailsClosedWithoutIntegrationsAndBindsToIntegrationsUnitOfWorkWhenLoaded()
    {
        var servicesNoIntegrations = new ServiceCollection();
        Core.Application.ApplicationServiceExtensions.AddCoreApplication(servicesNoIntegrations);
        servicesNoIntegrations.Any(d => d.ServiceType == typeof(IWebhookUnitOfWork)).Should().BeTrue();
        using var noIntProvider = servicesNoIntegrations.BuildServiceProvider();
        using var noIntScope = noIntProvider.CreateScope();
        var fallbackUow = noIntScope.ServiceProvider.GetRequiredService<IWebhookUnitOfWork>();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fallbackUow.SaveChangesAsync(CancellationToken.None)
        );
        ex.Message.Should().Contain("Integrations");

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "SqlServer",
                    ["ConnectionStrings:DefaultConnection"] =
                        "Server=localhost;Database=ScripeTest;Trusted_Connection=True;TrustServerCertificate=True;",
                }
            )
            .Build();
        var servicesWithIntegrations = new ServiceCollection();
        servicesWithIntegrations.AddLogging();
        servicesWithIntegrations.AddMemoryCache();
        servicesWithIntegrations.AddSingleton<IConfiguration>(config);
        Core.Application.ApplicationServiceExtensions.AddCoreApplication(
            servicesWithIntegrations,
            config
        );
        servicesWithIntegrations.AddScoped(_ => Substitute.For<IUnitOfWork>());
        servicesWithIntegrations.AddIntegrationsModule(config);
        servicesWithIntegrations.AddScoped<IntegrationsDbContext>(_ =>
            new SqlServerIntegrationsDbContext(
                new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
                    .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                    .Options,
                new DatabaseOptions(),
                Substitute.For<ICurrentUser>()
            )
        );
        servicesWithIntegrations.AddScoped(_ => Substitute.For<IUnitOfWork>());

        using var withIntProvider = servicesWithIntegrations.BuildServiceProvider();
        using var withIntScope = withIntProvider.CreateScope();
        var resolvedUow = withIntScope.ServiceProvider.GetRequiredService<IWebhookUnitOfWork>();
        resolvedUow.Should().BeOfType<IntegrationsUnitOfWork>();
        var ambientUow = withIntScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        ReferenceEquals(resolvedUow, ambientUow).Should().BeFalse();
    }

    [Fact]
    public void OutboxRetryScheduleTrackerBoundsTrackedEntriesAndPrunesExpired()
    {
        var tracker = new OutboxRetryScheduleTracker(
            baseDelay: TimeSpan.FromSeconds(10),
            maxDelay: TimeSpan.FromMinutes(5),
            maxJitterRatio: 0d,
            maxTrackedEntries: 2
        );

        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var id3 = Guid.NewGuid();
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        tracker.RecordFailure(id1, 1, start);
        tracker.RecordFailure(id2, 2, start);
        tracker.IsDue(id1, start.AddSeconds(5)).Should().BeFalse();
        tracker.IsDue(id2, start.AddSeconds(5)).Should().BeFalse();

        // Neither id1 nor id2 is expired at start+1s, so adding id3 must evict earliest-due id1.
        tracker.RecordFailure(id3, 1, start.AddSeconds(1));
        tracker.IsDue(id1, start.AddSeconds(2)).Should().BeTrue();
        tracker.IsDue(id2, start.AddSeconds(2)).Should().BeFalse();
        tracker.IsDue(id3, start.AddSeconds(2)).Should().BeFalse();
    }

    private static AesGcmWebhookSecretProtector CreateProtector(string key)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Webhooks:SecretEncryptionKey"] = key })
            .Build();
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);
        return new AesGcmWebhookSecretProtector(config, env);
    }

    public sealed record NestedCredentialMetadata(string Label, string ApiKey);

    public sealed record SensitiveSampleCommand(
        string DisplayName,
        string Password,
        string EncryptedApiKey,
        [property: AuditRedacted] string RedactedAuditNote,
        [property: AstraSensitive] string AnnotatedSensitive,
        [property: AstraRedact] string AnnotatedRedact,
        NestedCredentialMetadata Nested
    ) : IWebhookEmitter
    {
        public string WebhookEventType => "integration.updated";
    }

    public sealed record CreatedDtoWithSecret(string Id, [property: AstraSensitive] string Secret);

    private sealed class RecordingHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        public string? LastSignatureHeader { get; private set; }
        public string? LastTimestampHeader { get; private set; }
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            CallCount++;
            LastSignatureHeader = request.Headers.TryGetValues("X-Webhook-Signature", out var sigs)
                ? string.Join(",", sigs)
                : null;
            LastTimestampHeader = request.Headers.TryGetValues("X-Webhook-Timestamp", out var ts)
                ? string.Join(",", ts)
                : null;
            return Task.FromResult(responder(request));
        }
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
