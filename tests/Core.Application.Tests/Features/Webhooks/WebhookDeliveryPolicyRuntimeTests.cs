using System.Net;
using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Features.Webhooks;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Features.Webhooks.Queries;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using MsOptions = Microsoft.Extensions.Options.Options;
using NSubstitute;
using TestCommon.Authorization;

namespace Core.Application.Tests.Features.Webhooks;

/// <summary>
/// Runtime and SQLite persistence tests proving per-subscription HTTP timeouts,
/// strategy-driven retry scheduling, DeadLetterEnabled=false terminal Failed status
/// (excluded from replay, included in analytics/dashboard Failed totals without inflating
/// DeadLetteredCount), and scope-safe SubscribeAllEvents filtering in WebhookRepository.
/// </summary>
public sealed class WebhookDeliveryPolicyRuntimeTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private const string HexSecret = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task DeliveryEngine_HonorsPerSubscriptionTimeoutSeconds()
    {
        var handler = new DelayedHttpHandler(TimeSpan.FromSeconds(5));
        var factory = Substitute.For<IHttpClientFactory>();
        factory
            .CreateClient("WebhookDelivery")
            .Returns(_ => new HttpClient(handler, disposeHandler: false));

        var engine = new WebhookDeliveryEngine(
            factory,
            NullLogger<WebhookDeliveryEngine>.Instance,
            MsOptions.Create(new BrandingSettings())
        );
        var sub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Url = "https://1.1.1.1/slow",
            Secret = HexSecret,
            TimeoutSeconds = 1,
        };

        var log = await engine.DeliverAsync(
            sub,
            "user.created",
            "{}",
            Guid.NewGuid(),
            1,
            TenantA,
            CancellationToken.None
        );

        log.IsSuccess.Should().BeFalse();
        log.HttpStatusCode.Should().Be(0);
        log.ErrorMessage.Should().Be("Request timed out (1s)");
    }

    [Fact]
    public async Task WebhookService_UsesConfiguredBackoffAndMarksFailedWhenDlqDisabled()
    {
        var sub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Scope = WebhookScope.TenantOnly,
            Environment = WebhookEnvironment.Production,
            Url = "https://hooks.example.com/events",
            Events = ["user.created"],
            Secret = HexSecret,
            IsActive = true,
            MaxRetries = 2,
            RetryBackoffStrategy = WebhookRetryBackoffStrategy.Fixed,
            InitialRetryDelaySeconds = 45,
            MaxRetryDelaySeconds = 120,
            DeadLetterEnabled = false,
        };

        WebhookDeliveryLog? captured = null;
        var repo = Substitute.For<IWebhookRepository>();
        repo.GetActiveByEventAsync("user.created", Arg.Any<CancellationToken>()).Returns([sub]);
        repo.AddDeliveryLogAsync(Arg.Do<WebhookDeliveryLog>(l => captured = l), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var uow = Substitute.For<IWebhookUnitOfWork>();
        var engine = Substitute.For<IWebhookDeliveryEngine>();

        engine
            .DeliverAsync(
                sub,
                "user.created",
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                1,
                TenantA,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebhookDeliveryLog
                {
                    SubscriptionId = sub.Id,
                    TenantId = TenantA,
                    HttpStatusCode = 500,
                    IsSuccess = false,
                    LatencyMs = 15,
                }
            );

        var services = new ServiceCollection();
        services.AddScoped(_ => repo);
        services.AddScoped(_ => uow);
        using var provider = services.BuildServiceProvider();
        var service = new WebhookService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            engine,
            new FakeHostEnvironment(Environments.Production),
            NullLogger<WebhookService>.Instance
        );

        var before = DateTime.UtcNow;
        await service.DispatchAsync("user.created", new { ok = false }, TenantA, CancellationToken.None);
        var after = DateTime.UtcNow;

        captured.Should().NotBeNull();
        captured!.Status.Should().Be(DeliveryStatus.Retrying);
        captured.NextRetryAt.Should().NotBeNull();
        Assert.InRange(captured.NextRetryAt!.Value, before.AddSeconds(44), after.AddSeconds(46));

        // Non-retryable 400 with DeadLetterEnabled=false transitions straight to Failed (never DeadLettered).
        engine
            .DeliverAsync(
                sub,
                "user.created",
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                1,
                TenantA,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebhookDeliveryLog
                {
                    SubscriptionId = sub.Id,
                    TenantId = TenantA,
                    HttpStatusCode = 400,
                    IsSuccess = false,
                    LatencyMs = 10,
                }
            );

        await service.DispatchAsync("user.created", new { ok = false }, TenantA, CancellationToken.None);
        captured!.Status.Should().Be(DeliveryStatus.Failed);
        captured.NextRetryAt.Should().BeNull();
        sub.ConsecutiveFailures.Should().Be(1);
    }

    [Fact]
    public async Task Sqlite_RetryJob_Analytics_Dashboard_Replay_AndSubscribeAllScopeFilter()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var sub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Scope = WebhookScope.TenantOnly,
            Environment = WebhookEnvironment.Production,
            Url = "https://hooks.example.com/events",
            Events = ["user.created", "tenant.created"], // tampered platform event
            SubscribeAllEvents = true,
            Secret = HexSecret,
            IsActive = true,
            MaxRetries = 1,
            RetryBackoffStrategy = WebhookRetryBackoffStrategy.Linear,
            InitialRetryDelaySeconds = 20,
            MaxRetryDelaySeconds = 120,
            DeadLetterEnabled = false,
        };
        var dueAt = DateTime.UtcNow.AddSeconds(-5);
        dueAt = new DateTime(dueAt.Ticks - (dueAt.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
        var log = new WebhookDeliveryLog
        {
            Id = Guid.NewGuid(),
            SubscriptionId = sub.Id,
            TenantId = TenantA,
            EventDeliveryId = Guid.NewGuid(),
            EventType = "user.created",
            PayloadJson = "{}",
            RequestUrl = sub.Url,
            Status = DeliveryStatus.Retrying,
            NextRetryAt = dueAt,
            AttemptNumber = 1,
            MaxAttempts = 2,
            CreatedAt = DateTime.UtcNow.AddMinutes(-1),
        };

        await using (var seedDb = CreateDb(connection, tenantId: null))
        {
            await seedDb.Database.EnsureCreatedAsync();
            seedDb.WebhookSubscriptions.Add(sub);
            seedDb.WebhookDeliveryLogs.Add(log);
            await seedDb.SaveChangesAsync();
        }

        // SubscribeAllEvents guard blocks tampered platform-only event for tenant subscriptions.
        // Legacy SubscribeAllEvents=false tenant wildcard "*" still matches tenant events, never platform-only events.
        var legacyWildcardSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Scope = WebhookScope.TenantOnly,
            Environment = WebhookEnvironment.Production,
            Url = "https://hooks.example.com/legacy",
            Events = ["*"],
            SubscribeAllEvents = false,
            Secret = HexSecret,
            IsActive = true,
        };
        await using (var legacySeedDb = CreateDb(connection, tenantId: null))
        {
            legacySeedDb.WebhookSubscriptions.Add(legacyWildcardSub);
            await legacySeedDb.SaveChangesAsync();
        }

        await using (var filterDb = CreateDb(connection, tenantId: null))
        {
            var filterRepo = new WebhookRepository(filterDb, Substitute.For<ITenantHierarchyService>());
            (await filterRepo.GetActiveByEventAsync("tenant.created", CancellationToken.None)).Should().BeEmpty();
            (await filterRepo.GetActiveByEventAsync("user.created", CancellationToken.None)).Should().HaveCount(2);
        }

        // RetryJob exhausts attempt 2 -> Failed (DLQ disabled).
        var engine = Substitute.For<IWebhookDeliveryEngine>();
        engine
            .DeliverAsync(
                Arg.Any<WebhookSubscription>(),
                "user.created",
                "{}",
                log.EventDeliveryId,
                2,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebhookDeliveryLog
                {
                    SubscriptionId = sub.Id,
                    TenantId = TenantA,
                    HttpStatusCode = 502,
                    IsSuccess = false,
                    LatencyMs = 25,
                }
            );

        var envResolver = new WebhookHostEnvironmentResolver(
            MsOptions.Create(new WebhookRuntimeOptions { HostEnvironment = "Production" }),
            new FakeHostEnvironment(Environments.Production)
        );
        var services = new ServiceCollection();
        services.AddScoped<IntegrationsDbContext>(_ => CreateDb(connection, tenantId: null));
        services.AddScoped<ITenantHierarchyService>(_ => Substitute.For<ITenantHierarchyService>());
        services.AddScoped<IWebhookRepository, WebhookRepository>();
        services.AddScoped<IWebhookUnitOfWork>(sp =>
            new IntegrationsUnitOfWork(sp.GetRequiredService<IntegrationsDbContext>())
        );
        services.AddSingleton(engine);
        services.AddSingleton<IWebhookHostEnvironmentResolver>(envResolver);
        await using var provider = services.BuildServiceProvider();
        var job = new WebhookRetryJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<WebhookRetryJob>.Instance
        );
        await job.ExecuteAsync();

        await using var verifyDb = CreateDb(connection, tenantId: TenantA);
        var verifyRepo = new WebhookRepository(
            verifyDb,
            Substitute.For<ITenantHierarchyService>(),
            currentUser: FakeCurrentUser.Authenticated().ForTenant(TenantA)
        );
        var updatedLog = await verifyRepo.GetDeliveryLogByIdAsync(log.Id, CancellationToken.None);
        updatedLog!.Status.Should().Be(DeliveryStatus.Failed);
        updatedLog.NextRetryAt.Should().BeNull();

        // Excluded from Dead-Letter replay queue; replay handler refuses with Webhook.NotDeadLettered.
        var (_, dlqTotal) = await verifyRepo.GetDeadLettersAsync(sub.Id, 1, 20, CancellationToken.None);
        dlqTotal.Should().Be(0);
        var idEnc = CreateStubIdEncryption();
        var replayHandler = new ReplayDeadLetterCommandHandler(
            verifyRepo,
            new IntegrationsUnitOfWork(verifyDb),
            idEnc,
            FakeCurrentUser.Authenticated().ForTenant(TenantA),
            Substitute.For<ILocalizer>(),
            NullLogger<ReplayDeadLetterCommandHandler>.Instance
        );
        var replayResult = await replayHandler.Handle(
            new ReplayDeadLetterCommand(idEnc.Encrypt(log.Id)),
            CancellationToken.None
        );
        replayResult.IsSuccess.Should().BeFalse();
        replayResult.Error.Code.Should().Be("Webhook.NotDeadLettered");

        // Analytics and Dashboard count Failed in Failed totals without inflating DeadLetteredCount.
        var analytics = await verifyRepo.GetAnalyticsSummaryAsync(sub.Id, CancellationToken.None);
        analytics.FailedEvents.Should().Be(1);
        analytics.DeadLetteredCount.Should().Be(0);

        var dashHandler = new GetWebhookDashboardSummaryQueryHandler(
            verifyRepo,
            idEnc,
            FakeCurrentUser.Authenticated().ForTenant(TenantA)
        );
        var dash = await dashHandler.Handle(new GetWebhookDashboardSummaryQuery(Days: 30), CancellationToken.None);
        dash.IsSuccess.Should().BeTrue();
        dash.Value.FailedCount.Should().Be(1);
        dash.Value.DeadLetteredCount.Should().Be(0);
    }

    private static TestIntegrationsDbContext CreateDb(SqliteConnection connection, Guid? tenantId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        var options = new DbContextOptionsBuilder<TestIntegrationsDbContext>()
            .UseSqlite(connection)
            .Options;
        return new TestIntegrationsDbContext(options, new DatabaseOptions(), user);
    }

    private static IIdEncryptionService CreateStubIdEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.ArgAt<Guid>(0):N}");
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.ArgAt<string>(0);
                return raw.StartsWith("enc_", StringComparison.Ordinal)
                    && Guid.TryParseExact(raw[4..], "N", out var g)
                    ? g
                    : null;
            });
        return enc;
    }

    private sealed class DelayedHttpHandler(TimeSpan delay) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            await Task.Delay(delay, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json"),
            };
        }
    }

    private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Core.Application.Tests";
        public string ContentRootPath { get; set; } = Directory.GetCurrentDirectory();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class TestIntegrationsDbContext(
        DbContextOptions<TestIntegrationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    ) : IntegrationsDbContext(options, databaseOptions, currentUser);
}
