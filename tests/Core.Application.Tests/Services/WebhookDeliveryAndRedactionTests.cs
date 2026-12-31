using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AstraFlow.Assertions;
using AstraFlow.Security;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Features.Webhooks;
using Core.Application.Idempotency;
using Core.Application.RowLevelSecurity;
using Core.Application.Security;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.Security;
using Core.Infrastructure.Services;
using Identity.Application.Commands.User;
using Identity.Application.DTOs.Auth;
using Integrations.Infrastructure;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;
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
        env.EnvironmentName.Returns(Environments.Production);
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

    [Fact]
    public async Task DispatchAsyncUnderEnforcedSqliteRlsPersistsCrossTenantAndPreAuthAndIsolatesFailures()
    {
        var parentTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var childTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy
            .IsDescendantOrSameAsync(parentTenantId, childTenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var parentSubId = Guid.NewGuid();
        var allTenantsSubId = Guid.NewGuid();
        var platformSubId = Guid.NewGuid();

        var seedUser = FakeCurrentUser.SystemProtectedUser();
        await using (
            var seedDb = CreateSqliteRlsDbContext(connection, seedUser, RlsEnforcementMode.Off)
        )
        {
            await seedDb.Database.EnsureCreatedAsync();
            seedDb.WebhookSubscriptions.AddRange(
                new WebhookSubscription
                {
                    Id = parentSubId,
                    TenantId = parentTenantId,
                    Scope = WebhookScope.TenantWithChildren,
                    Url = "https://1.1.1.1/parent-hook",
                    Secret = new string('a', 64),
                    Events = ["order.created"],
                    IsActive = true,
                    MaxRetries = 3,
                },
                new WebhookSubscription
                {
                    Id = allTenantsSubId,
                    TenantId = null,
                    Scope = WebhookScope.AllTenants,
                    Url = "https://1.1.1.1/global-hook",
                    Secret = new string('b', 64),
                    Events = ["order.created", "account.registered"],
                    IsActive = true,
                    MaxRetries = 3,
                },
                new WebhookSubscription
                {
                    Id = platformSubId,
                    TenantId = null,
                    Scope = WebhookScope.PlatformOnly,
                    Url = "https://1.1.1.1/platform-hook",
                    Secret = new string('c', 64),
                    Events = ["account.registered"],
                    IsActive = true,
                    MaxRetries = 3,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        // 1. Authenticated child tenant command writes Hybrid DeliveryLogs for Parent (TenantWithChildren) and Platform (AllTenants) subs under Enforce.
        var tenantCaller = FakeCurrentUser.Authenticated().ForTenant(childTenantId);
        using (var sp = BuildSqliteRlsServiceProvider(connection, tenantCaller, hierarchy))
        {
            var env1 = Substitute.For<IHostEnvironment>();
            env1.EnvironmentName.Returns(Environments.Production);
            var service = new WebhookService(
                sp.GetRequiredService<IServiceScopeFactory>(),
                Substitute.For<IWebhookDeliveryEngine>(),
                env1,
                NullLogger<WebhookService>.Instance,
                MsOptions.Create(
                    new WebhookDispatchOptions { DeferCommandDeliveryToBackground = true }
                )
            );

            await service.DispatchAsync(
                "order.created",
                new { orderId = "ord_1" },
                childTenantId,
                CancellationToken.None
            );
        }

        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);

        // 2. Unauthenticated pre-auth dispatch (tenantId == null) writes PlatformOnly + AllTenants DeliveryLogs under Enforce.
        var anonCaller = FakeCurrentUser.Anonymous();
        using (var sp = BuildSqliteRlsServiceProvider(connection, anonCaller, hierarchy))
        {
            var env1 = Substitute.For<IHostEnvironment>();
            env1.EnvironmentName.Returns(Environments.Production);
            var service = new WebhookService(
                sp.GetRequiredService<IServiceScopeFactory>(),
                Substitute.For<IWebhookDeliveryEngine>(),
                env1,
                NullLogger<WebhookService>.Instance,
                MsOptions.Create(
                    new WebhookDispatchOptions { DeferCommandDeliveryToBackground = true }
                )
            );

            await service.DispatchAsync(
                "account.registered",
                new { accountId = "acc_1" },
                tenantId: null,
                CancellationToken.None
            );
        }

        RlsElevationScope.AmbientReason.Should().Be(RlsElevationReason.None);

        await using (
            var verifyDb = CreateSqliteRlsDbContext(connection, seedUser, RlsEnforcementMode.Off)
        )
        {
            var logs = await verifyDb
                .WebhookDeliveryLogs.IgnoreQueryFilters()
                .OrderBy(l => l.CreatedAt)
                .ToListAsync();
            logs.Should().HaveCount(4);
            logs.Any(l => l.SubscriptionId == parentSubId && l.TenantId == parentTenantId && l.EventTenantId == childTenantId)
                .Should()
                .BeTrue();
            logs.Any(l => l.SubscriptionId == allTenantsSubId && l.TenantId == null && l.EventTenantId == childTenantId)
                .Should()
                .BeTrue();
            logs.Any(l => l.SubscriptionId == allTenantsSubId && l.TenantId == null && l.EventTenantId == null)
                .Should()
                .BeTrue();
            logs.Any(l => l.SubscriptionId == platformSubId && l.TenantId == null && l.EventTenantId == null)
                .Should()
                .BeTrue();
        }

        // 3. Per-subscriber failure isolation: failing UoW on subscriber 1 must never poison subscriber 2 or increment failing sub stats.
        var failingSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Scope = WebhookScope.TenantOnly,
            Url = "https://1.1.1.1/sub1",
            Events = ["user.created"],
            MaxRetries = 2,
            IsActive = true,
        };
        var healthySub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Scope = WebhookScope.TenantOnly,
            Url = "https://1.1.1.1/sub2",
            Events = ["user.created"],
            MaxRetries = 2,
            IsActive = true,
        };

        var scopeNum = 0;
        var failingRepo = Substitute.For<IWebhookRepository>();
        failingRepo
            .GetActiveByEventAsync("user.created", Arg.Any<CancellationToken>())
            .Returns([failingSub, healthySub]);
        var healthyRepo = Substitute.For<IWebhookRepository>();
        var failingUow = Substitute.For<IWebhookUnitOfWork>();
        failingUow
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException("Simulated DB write failure."));
        var healthyUow = Substitute.For<IWebhookUnitOfWork>();

        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        scopeFactory
            .CreateScope()
            .Returns(_ =>
            {
                var call = Interlocked.Increment(ref scopeNum);
                // Scope 1: initial GetActiveByEventAsync; Scope 2: failingSub; Scope 3: healthySub
                var repoForScope = call == 2 ? failingRepo : healthyRepo;
                if (call == 1)
                {
                    repoForScope = failingRepo;
                }

                var uowForScope = call == 2 ? failingUow : healthyUow;
                var sc = Substitute.For<IServiceScope>();
                var p = Substitute.For<IServiceProvider>();
                p.GetService(typeof(IWebhookRepository)).Returns(repoForScope);
                p.GetService(typeof(IWebhookUnitOfWork)).Returns(uowForScope);
                p.GetService(typeof(IRlsElevationScope)).Returns(new RlsElevationScope());
                sc.ServiceProvider.Returns(p);
                return sc;
            });

        var isolatedEnv = Substitute.For<IHostEnvironment>();
        isolatedEnv.EnvironmentName.Returns(Environments.Production);
        var isolatedService = new WebhookService(
            scopeFactory,
            Substitute.For<IWebhookDeliveryEngine>(),
            isolatedEnv,
            new RecordingLogger<WebhookService>(),
            MsOptions.Create(
                new WebhookDispatchOptions { DeferCommandDeliveryToBackground = true }
            )
        );

        await isolatedService.DispatchAsync(
            "user.created",
            new { id = "u_99" },
            TenantId,
            CancellationToken.None
        );

        await failingRepo
            .DidNotReceiveWithAnyArgs()
            .IncrementStatsAtomicAsync(default, default, default, default, default);
        await healthyRepo
            .Received(1)
            .AddDeliveryLogAsync(
                Arg.Is<WebhookDeliveryLog>(l => l.SubscriptionId == healthySub.Id),
                Arg.Any<CancellationToken>()
            );
        await healthyUow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await healthyRepo
            .Received(1)
            .IncrementStatsAtomicAsync(
                healthySub.Id,
                incrementTotal: true,
                incrementSuccess: false,
                incrementFailed: false,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task WebhookServiceSyncFallbackPreservesRetryAfterAndDeadLettersPermanentFailures()
    {
        var protector = CreateProtector(MasterKey);
        var validSecret = protector.Protect(
            Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),
            TenantId
        );

        var throttledSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Scope = WebhookScope.TenantOnly,
            Url = "https://1.1.1.1/rate-limited",
            Secret = validSecret,
            Events = ["invoice.paid"],
            MaxRetries = 3,
            IsActive = true,
        };
        var clientErrSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Scope = WebhookScope.TenantOnly,
            Url = "https://1.1.1.1/bad-request",
            Secret = validSecret,
            Events = ["invoice.paid"],
            MaxRetries = 3,
            IsActive = true,
        };
        var blockedSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Scope = WebhookScope.TenantOnly,
            Url = "https://127.0.0.1/internal",
            Secret = validSecret,
            Events = ["invoice.paid"],
            MaxRetries = 3,
            IsActive = true,
        };

        var httpFactory = Substitute.For<IHttpClientFactory>();
        httpFactory
            .CreateClient("WebhookDelivery")
            .Returns(ci => new HttpClient(
                new RecordingHttpHandler(req =>
                {
                    if (req.RequestUri?.AbsolutePath.Contains("rate-limited") == true)
                    {
                        var r = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                        r.Headers.RetryAfter =
                            new System.Net.Http.Headers.RetryConditionHeaderValue(
                                TimeSpan.FromSeconds(120)
                            );
                        return r;
                    }

                    return new HttpResponseMessage(HttpStatusCode.BadRequest)
                    {
                        Content = new StringContent("bad payload", Encoding.UTF8, "text/plain"),
                    };
                }),
                disposeHandler: false
            ));

        var engine = new WebhookDeliveryEngine(
            httpFactory,
            NullLogger<WebhookDeliveryEngine>.Instance,
            MsOptions.Create(new BrandingSettings()),
            protector
        );

        var logs = new List<WebhookDeliveryLog>();
        var repo = Substitute.For<IWebhookRepository>();
        repo.GetActiveByEventAsync("invoice.paid", Arg.Any<CancellationToken>())
            .Returns([throttledSub, clientErrSub, blockedSub]);
        repo.AddDeliveryLogAsync(Arg.Any<WebhookDeliveryLog>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                logs.Add(ci.Arg<WebhookDeliveryLog>());
                return Task.CompletedTask;
            });

        var uow = Substitute.For<IWebhookUnitOfWork>();
        using var sp = new ServiceCollection()
            .AddScoped(_ => repo)
            .AddScoped<IWebhookUnitOfWork>(_ => uow)
            .AddSingleton<IRlsElevationScope, RlsElevationScope>()
            .BuildServiceProvider();

        var syncEnv = Substitute.For<IHostEnvironment>();
        syncEnv.EnvironmentName.Returns(Environments.Production);
        var service = new WebhookService(
            sp.GetRequiredService<IServiceScopeFactory>(),
            engine,
            syncEnv,
            NullLogger<WebhookService>.Instance,
            MsOptions.Create(
                new WebhookDispatchOptions { DeferCommandDeliveryToBackground = false }
            )
        );

        var beforeUtc = DateTime.UtcNow;
        await service.DispatchAsync(
            "invoice.paid",
            new { invoiceId = "inv_1" },
            TenantId,
            CancellationToken.None
        );

        logs.Should().HaveCount(3);
        var throttledLog = logs.Single(l => l.SubscriptionId == throttledSub.Id);
        throttledLog.Status.Should().Be(DeliveryStatus.Retrying);
        throttledLog.NextRetryAt.Should().NotBeNull();
        throttledLog.NextRetryAt!.Value.Should().BeAfter(beforeUtc.AddSeconds(100));

        var badRequestLog = logs.Single(l => l.SubscriptionId == clientErrSub.Id);
        badRequestLog.Status.Should().Be(DeliveryStatus.DeadLettered);
        badRequestLog.NextRetryAt.Should().BeNull();

        var ssrfBlockedLog = logs.Single(l => l.SubscriptionId == blockedSub.Id);
        ssrfBlockedLog.Status.Should().Be(DeliveryStatus.DeadLettered);
        ssrfBlockedLog.NextRetryAt.Should().BeNull();

        await repo
            .Received(1)
            .IncrementStatsAtomicAsync(clientErrSub.Id, true, false, true, Arg.Any<CancellationToken>());
        await repo
            .Received(1)
            .IncrementStatsAtomicAsync(blockedSub.Id, true, false, true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DispatchBehaviorBlocksTwoFactorSnakeCaseJsonElementAndSecretScalarResultsWhileKeepingMappingFields()
    {
        var webhookService = Substitute.For<IWebhookService>();
        var capturedPayloads = new List<object>();
        webhookService
            .DispatchAsync(
                Arg.Any<string>(),
                Arg.Any<object>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                capturedPayloads.Add(ci.ArgAt<object>(1));
                return Task.CompletedTask;
            });

        using var sp = new ServiceCollection().AddSingleton(webhookService).BuildServiceProvider();
        var currentUser = FakeCurrentUser.Authenticated().WithId(Guid.NewGuid()).ForTenant(TenantId);

        // 1. Live ChangeUserPasswordCommand: TwoFactorCode, CurrentPassword, NewPassword, StepUpToken, EnforceStrictStepUp all scrubbed.
        var pwdCommand = new ChangeUserPasswordCommand(
            UserId: "usr_42",
            CurrentPassword: "OldPassword!123",
            NewPassword: "NewPassword!456",
            TwoFactorCode: "991827",
            RefreshToken: "rt_secret_refresh",
            DeviceInfo: "Chrome/Win11",
            IpAddress: "198.51.100.10"
        )
        {
            StepUpToken = "sudo_step_secret",
        };
        var pwdBehavior = new WebhookDispatchBehavior<
            ChangeUserPasswordCommand,
            Result<TokenResponse>
        >(
            sp,
            currentUser,
            Substitute.For<IIdEncryptionService>(),
            NullLogger<WebhookDispatchBehavior<ChangeUserPasswordCommand, Result<TokenResponse>>>.Instance
        );
        await pwdBehavior.Handle(
            pwdCommand,
            () =>
                Task.FromResult(
                    Result.Success(
                        new TokenResponse("jwt_access", "rt_new", DateTime.UtcNow.AddHours(1))
                    )
                ),
            CancellationToken.None
        );

        var pwdJson = JsonSerializer.Serialize(capturedPayloads[0]);
        pwdJson.Should().Contain("usr_42");
        pwdJson.Should().Contain("Chrome/Win11");
        pwdJson.Should().NotContain("991827");
        pwdJson.Should().NotContain("OldPassword!123");
        pwdJson.Should().NotContain("NewPassword!456");
        pwdJson.Should().NotContain("rt_secret_refresh");
        pwdJson.Should().NotContain("sudo_step_secret");
        pwdJson.Should().NotContain("enforceStrictStepUp");
        pwdJson.Should().NotContain("jwt_access");

        // 2. JsonElement, JsonObject, IEnumerable<KeyValuePair>, snake/kebab keys, whole-token Pin, IContainsSecretsInResponse scalar, and leaf values.
        using var jsonDoc = JsonDocument.Parse(
            """
            {
              "api_key": "secret_json_api",
              "nested": { "private_key": "secret_priv", "region": "eu-west-1" },
              "items": [ { "bearerNote": "Bearer eyJ_hidden_jwt", "label": "safe-item" } ]
            }
            """
        );
        var jsonNode = JsonNode.Parse(
            """{"signing_key":"wh_node_secret","webhook_mode":"strict"}"""
        );
        var complexCommand = new RichSanitizationCommand(
            ClaimMappingJson: "{\"email\":\"mail\"}",
            ShippingAddress: "100 Stadium Way",
            Grouping: "SeniorSquad",
            PinCode: "4321",
            UserCustomFieldValues: new Dictionary<string, object?>
            {
                ["api_key"] = "raw_dict_api_secret",
                ["x-api-key"] = "raw_header_api_secret",
                ["two_factor_code"] = "654321",
                ["connection_string"] = "Server=prod;Password=supersecret;",
                ["allowedNote"] = "sc_live_embedded_key_value",
                ["safeLabel"] = "Coach Portal",
                ["rawElement"] = jsonDoc.RootElement.Clone(),
                ["rawNode"] = jsonNode,
            },
            KeyValuePairs:
            [
                new KeyValuePair<string, object?>("recovery_code", "rec_hidden_01"),
                new KeyValuePair<string, object?>("tier", "enterprise"),
            ]
        );

        var complexBehavior = new WebhookDispatchBehavior<
            RichSanitizationCommand,
            Result<string>
        >(
            sp,
            currentUser,
            Substitute.For<IIdEncryptionService>(),
            NullLogger<WebhookDispatchBehavior<RichSanitizationCommand, Result<string>>>.Instance
        );
        await complexBehavior.Handle(
            complexCommand,
            () => Task.FromResult(Result.Success("sc_live_scalar_secret_do_not_emit")),
            CancellationToken.None
        );

        var payload2 = (Dictionary<string, object?>)capturedPayloads[1];
        payload2.ContainsKey("resultId").Should().BeFalse();
        payload2.ContainsKey("restrictableResource").Should().BeFalse();
        var json2 = JsonSerializer.Serialize(payload2);
        json2.Should().Contain("claimMappingJson");
        json2.Should().Contain("shippingAddress");
        json2.Should().Contain("SeniorSquad");
        json2.Should().Contain("Coach Portal");
        json2.Should().Contain("eu-west-1");
        json2.Should().Contain("safe-item");
        json2.Should().Contain("strict");
        json2.Should().Contain("enterprise");
        json2.Should().NotContain("4321");
        json2.Should().NotContain("secret_json_api");
        json2.Should().NotContain("secret_priv");
        json2.Should().NotContain("eyJ_hidden_jwt");
        json2.Should().NotContain("wh_node_secret");
        json2.Should().NotContain("raw_dict_api_secret");
        json2.Should().NotContain("raw_header_api_secret");
        json2.Should().NotContain("654321");
        json2.Should().NotContain("supersecret");
        json2.Should().NotContain("sc_live_embedded_key_value");
        json2.Should().NotContain("rec_hidden_01");
        json2.Should().NotContain("sc_live_scalar_secret_do_not_emit");
    }

    [Fact]
    public void SecretProtectorWithNullKeyMaterialEncryptsWithActiveDataProtectionKeyAheadOfPreviousKeys()
    {
        const string activeDpKey = "active-dp-key-must-be-at-least-32-characters-long!";
        const string retiredWhKey = "retired-wh-key-must-be-at-least-32-characters-long!";

        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);

        var protectorConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["DataProtection:EncryptionKey"] = activeDpKey,
                    ["Webhooks:PreviousSecretEncryptionKeys"] = retiredWhKey,
                }
            )
            .Build();
        var protector = new AesGcmWebhookSecretProtector(
            protectorConfig,
            env,
            keyMaterial: null
        );

        var activeOnlyConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["DataProtection:EncryptionKey"] = activeDpKey }
            )
            .Build();
        var activeOnlyProtector = new AesGcmWebhookSecretProtector(
            activeOnlyConfig,
            env,
            keyMaterial: null
        );

        var retiredProtector = CreateProtector(retiredWhKey);

        var freshSecret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var protectedWithActive = protector.Protect(freshSecret, TenantId);

        // New ciphertexts must decrypt using active DataProtection:EncryptionKey alone (retired key is NOT primary).
        activeOnlyProtector.Unprotect(protectedWithActive, TenantId).Should().Be(freshSecret);
        retiredProtector.TryUnprotect(protectedWithActive, TenantId, out _).Should().BeFalse();

        // Historical ciphertexts encrypted under PreviousSecretEncryptionKeys still decrypt during rotation grace.
        var oldSecret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var legacyCiphertext = retiredProtector.Protect(oldSecret, TenantId);
        protector.Unprotect(legacyCiphertext, TenantId).Should().Be(oldSecret);
    }

    [Fact]
    public async Task DeliverAsyncPropagatesExternalCancelScrubsUrlsWalksInnerSsrfAndRejectsNonHexWithoutProtector()
    {
        var protector = CreateProtector(MasterKey);
        var validHex = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var encrypted = protector.Protect(validHex, TenantId);

        var validSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Url = "https://1.1.1.1/hook?token=secret_query_leak",
            Secret = encrypted,
        };

        // 1. External caller cancellation propagates OperationCanceledException cleanly.
        var cts = new CancellationTokenSource();
        var cancelFactory = Substitute.For<IHttpClientFactory>();
        cancelFactory
            .CreateClient("WebhookDelivery")
            .Returns(_ => new HttpClient(
                new RecordingHttpHandler(_ =>
                {
                    cts.Cancel();
                    throw new OperationCanceledException(cts.Token);
                }),
                disposeHandler: false
            ));
        var cancelEngine = new WebhookDeliveryEngine(
            cancelFactory,
            NullLogger<WebhookDeliveryEngine>.Instance,
            MsOptions.Create(new BrandingSettings()),
            protector
        );
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            cancelEngine.DeliverAsync(
                validSub,
                "user.created",
                "{}",
                Guid.NewGuid(),
                1,
                TenantId,
                cts.Token
            )
        );

        // 2. Wrapped InnerException SSRF normalizes cleanly.
        var innerSsrfFactory = Substitute.For<IHttpClientFactory>();
        innerSsrfFactory
            .CreateClient("WebhookDelivery")
            .Returns(_ => new HttpClient(
                new RecordingHttpHandler(_ =>
                    throw new InvalidOperationException(
                        "Outer socket failure",
                        new HttpRequestException("blocked by SSRF policy on target IP")
                    )
                ),
                disposeHandler: false
            ));
        var innerSsrfEngine = new WebhookDeliveryEngine(
            innerSsrfFactory,
            NullLogger<WebhookDeliveryEngine>.Instance,
            MsOptions.Create(new BrandingSettings()),
            protector
        );
        var ssrfResult = await innerSsrfEngine.DeliverAsync(
            validSub,
            "user.created",
            "{}",
            Guid.NewGuid(),
            1,
            TenantId,
            CancellationToken.None
        );
        ssrfResult.ErrorMessage.Should().Be("URL blocked: private/internal addresses are not allowed.");

        // 3. Transport exception strips query/userinfo secrets from ErrorMessage and caps length <= 2000.
        var noisyUrlFactory = Substitute.For<IHttpClientFactory>();
        noisyUrlFactory
            .CreateClient("WebhookDelivery")
            .Returns(_ => new HttpClient(
                new RecordingHttpHandler(_ =>
                    throw new HttpRequestException(
                        $"Connection reset to https://user:pw@1.1.1.1/hook?token=secret_query_leak ({new string('z', 3000)})"
                    )
                ),
                disposeHandler: false
            ));
        var noisyEngine = new WebhookDeliveryEngine(
            noisyUrlFactory,
            NullLogger<WebhookDeliveryEngine>.Instance,
            MsOptions.Create(new BrandingSettings()),
            protector
        );
        var noisyResult = await noisyEngine.DeliverAsync(
            validSub,
            "user.created",
            "{}",
            Guid.NewGuid(),
            1,
            TenantId,
            CancellationToken.None
        );
        var errorText = noisyResult.ErrorMessage ?? string.Empty;
        errorText.Should().NotBeEmpty();
        errorText.Should().NotContain("secret_query_leak");
        errorText.Should().NotContain("user:pw");
        errorText.Length.Should().BeLessThanOrEqualTo(2_000);

        // 4. Null secret protector rejects non-64-hex arbitrary secrets fail-closed.
        var noProtectorEngine = new WebhookDeliveryEngine(
            noisyUrlFactory,
            NullLogger<WebhookDeliveryEngine>.Instance,
            MsOptions.Create(new BrandingSettings()),
            secretProtector: null
        );
        var nonHexSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Url = "https://1.1.1.1/hook",
            Secret = "plain-non-hex-secret",
        };
        var rejected = await noProtectorEngine.DeliverAsync(
            nonHexSub,
            "user.created",
            "{}",
            Guid.NewGuid(),
            1,
            TenantId,
            CancellationToken.None
        );
        rejected.IsSuccess.Should().BeFalse();
        rejected.ErrorMessage.Should().Contain("custody");
    }

    private static SqliteWebhookRlsDbContext CreateSqliteRlsDbContext(
        SqliteConnection connection,
        ICurrentUser currentUser,
        RlsEnforcementMode mode
    )
    {
        var rlsElevation = new RlsElevationScope();
        var accessor = new RlsSessionContextAccessor(currentUser, rlsElevation);
        var interceptor = new TenantWriteGuardInterceptor(
            accessor,
            MsOptions.Create(new RowLevelSecurityOptions { Enabled = true, EnforcementMode = mode }),
            NullLogger<TenantWriteGuardInterceptor>.Instance
        );
        var efOptions = new DbContextOptionsBuilder<SqliteWebhookRlsDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(interceptor)
            .Options;

        return new SqliteWebhookRlsDbContext(efOptions, new DatabaseOptions(), currentUser);
    }

    private static ServiceProvider BuildSqliteRlsServiceProvider(
        SqliteConnection connection,
        ICurrentUser currentUser,
        ITenantHierarchyService hierarchy
    )
    {
        var services = new ServiceCollection();
        services.AddSingleton(currentUser);
        services.AddSingleton(hierarchy);
        services.AddSingleton<IRlsElevationScope, RlsElevationScope>();
        services.AddScoped<IntegrationsDbContext>(_ =>
            CreateSqliteRlsDbContext(connection, currentUser, RlsEnforcementMode.Enforce)
        );
        services.AddScoped<IWebhookRepository, WebhookRepository>();
        services.AddScoped<IntegrationsUnitOfWork>();
        services.AddScoped<IWebhookUnitOfWork>(sp =>
            sp.GetRequiredService<IntegrationsUnitOfWork>()
        );
        return services.BuildServiceProvider();
    }

    private sealed class SqliteWebhookRlsDbContext(
        DbContextOptions<SqliteWebhookRlsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    ) : IntegrationsDbContext(options, databaseOptions, currentUser)
    {
        protected override string? Schema => null;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                entityType.SetSchema(null);
            }
        }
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

    public sealed record RichSanitizationCommand(
        string ClaimMappingJson,
        string ShippingAddress,
        string Grouping,
        string PinCode,
        Dictionary<string, object?> UserCustomFieldValues,
        List<KeyValuePair<string, object?>> KeyValuePairs
    ) : IWebhookEmitter, IContainsSecretsInResponse
    {
        public string WebhookEventType => "settings.updated";
        public string RestrictableResource { get; init; } = "WebhookSettings";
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
