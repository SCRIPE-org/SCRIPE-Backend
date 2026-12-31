using System.Collections.Concurrent;
using System.Globalization;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.Webhooks;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.Services;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using TestCommon.Authorization;

namespace Core.Application.Tests.Features.Webhooks;

/// <summary>
/// Regression tests verifying outbound webhook retry classification, bounded 429 Retry-After
/// scheduling, atomic SQLite claim deduplication, distributed lock guarding, host-only dead-letter
/// logging, analytics failure counting, and replay inactive/SSRF guards.
/// </summary>
public sealed class WebhookRetryAndReplayIsolationTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Theory]
    [InlineData(400, true)]
    [InlineData(401, true)]
    [InlineData(403, true)]
    [InlineData(404, true)]
    [InlineData(410, true)]
    [InlineData(422, true)]
    [InlineData(408, false)]
    [InlineData(429, false)]
    [InlineData(500, false)]
    [InlineData(502, false)]
    [InlineData(503, false)]
    [InlineData(504, false)]
    [InlineData(0, false)]
    [InlineData(200, false)]
    [InlineData(204, false)]
    public void RetryPolicy_ClassifiesHttpStatusCodes(int statusCode, bool shouldDeadLetter)
    {
        WebhookRetryPolicy.ShouldDeadLetterImmediately(statusCode, errorMessage: null)
            .Should()
            .Be(shouldDeadLetter);
    }

    [Fact]
    public void RetryPolicy_SsrfBlockDeadLettersImmediately()
    {
        WebhookRetryPolicy.ShouldDeadLetterImmediately(
                httpStatusCode: 0,
                errorMessage: "URL blocked: private/internal addresses are not allowed."
            )
            .Should()
            .BeTrue();
    }

    [Fact]
    public void RetryPolicy_ParsesDeltaSecondsHttpDateAndCapsHostileRetryAfter()
    {
        var now = new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

        WebhookRetryPolicy.ParseRetryAfter("120", now).Should().Be(TimeSpan.FromSeconds(120));
        WebhookRetryPolicy.ParseRetryAfter("0", now).Should().Be(WebhookRetryPolicy.MinRetryAfterDelay);
        WebhookRetryPolicy.ParseRetryAfter("-15", now).Should().Be(WebhookRetryPolicy.MinRetryAfterDelay);
        WebhookRetryPolicy.ParseRetryAfter("999999", now).Should().Be(WebhookRetryPolicy.MaxRetryDelay);

        var httpDate = now.AddMinutes(3).ToString("R", CultureInfo.InvariantCulture);
        WebhookRetryPolicy.ParseRetryAfter(httpDate, now).Should().Be(TimeSpan.FromMinutes(3));

        WebhookRetryPolicy.ParseRetryAfter("not-a-date", now).Should().BeNull();
        WebhookRetryPolicy.ParseRetryAfter("", now).Should().BeNull();
    }

    [Fact]
    public void RetryPolicy_ComputeNextRetryDelay_Honors429AndAppliesBoundedJitter()
    {
        WebhookRetryPolicy.ComputeNextRetryDelay(
                attemptNumber: 1,
                httpStatusCode: 429,
                retryAfterHeader: TimeSpan.FromSeconds(150),
                jitterFactor: 1.0
            )
            .Should()
            .Be(TimeSpan.FromSeconds(150));

        WebhookRetryPolicy.ComputeNextRetryDelay(
                attemptNumber: 1,
                httpStatusCode: 429,
                retryAfterHeader: TimeSpan.FromHours(12),
                jitterFactor: 0.0
            )
            .Should()
            .Be(WebhookRetryPolicy.MaxRetryDelay);

        WebhookRetryPolicy.ComputeNextRetryDelay(
                attemptNumber: 1,
                httpStatusCode: 500,
                retryAfterHeader: null,
                jitterFactor: 0.0
            )
            .Should()
            .Be(TimeSpan.FromSeconds(10));

        WebhookRetryPolicy.ComputeNextRetryDelay(
                attemptNumber: 1,
                httpStatusCode: 500,
                retryAfterHeader: null,
                jitterFactor: 1.0
            )
            .Should()
            .Be(TimeSpan.FromSeconds(12));
    }

    [Fact]
    public void RetryPolicy_GetSafeLogHost_StripsPathQueryFragmentAndUserInfo()
    {
        WebhookRetryPolicy.GetSafeLogHost("https://user:pass@hooks.example.com/v1/events?token=secret#frag")
            .Should()
            .Be("https://hooks.example.com");

        WebhookRetryPolicy.GetSafeLogHost("not-a-url").Should().Be("[invalid-url]");
    }

    [Fact]
    public async Task TryClaimRetryAsync_AllowsSingleWinnerAndRecoversAfterLeaseExpiry()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var sub = CreateSubscription(TenantA);
        var now = DateTime.UtcNow;
        var log = CreateDeliveryLog(
            sub,
            DeliveryStatus.Retrying,
            nextRetryAt: now.AddSeconds(-5),
            attemptNumber: 1,
            maxAttempts: 4
        );
        await harness.SeedAsync(sub, log);

        await using var db1 = harness.CreateDb(tenantId: null);
        await using var db2 = harness.CreateDb(tenantId: null);
        var hierarchy = Substitute.For<ITenantHierarchyService>();
        var repo1 = new WebhookRepository(db1, hierarchy);
        var repo2 = new WebhookRepository(db2, hierarchy);

        var leaseUntil = now.Add(WebhookRetryPolicy.ClaimLeaseDuration);
        var first = await repo1.TryClaimRetryAsync(log.Id, now, leaseUntil);
        var second = await repo2.TryClaimRetryAsync(log.Id, now.AddSeconds(5), now.AddMinutes(3));
        var afterExpiry = await repo2.TryClaimRetryAsync(
            log.Id,
            leaseUntil.AddSeconds(1),
            leaseUntil.AddMinutes(2)
        );

        first.Should().BeTrue();
        second.Should().BeFalse();
        afterExpiry.Should().BeTrue();
    }

    [Fact]
    public async Task GetAnalyticsSummaryAsync_DoesNotDuplicateDeadLetteredAsFailed()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var sub = CreateSubscription(TenantA);
        var now = DateTime.UtcNow;
        await harness.SeedAsync(
            sub,
            CreateDeliveryLog(sub, DeliveryStatus.Delivered, null, 1, 4, isSuccess: true, latencyMs: 100, createdAt: now.AddMinutes(-5)),
            CreateDeliveryLog(sub, DeliveryStatus.Delivered, null, 1, 4, isSuccess: true, latencyMs: 200, createdAt: now.AddMinutes(-4)),
            CreateDeliveryLog(sub, DeliveryStatus.Retrying, now.AddMinutes(1), 1, 4, isSuccess: false, latencyMs: 300, createdAt: now.AddMinutes(-3)),
            CreateDeliveryLog(sub, DeliveryStatus.DeadLettered, null, 4, 4, isSuccess: false, latencyMs: 400, createdAt: now.AddMinutes(-2)),
            CreateDeliveryLog(sub, DeliveryStatus.Pending, null, 0, 4, isSuccess: false, latencyMs: 0, createdAt: now.AddMinutes(-1))
        );

        await using var db = harness.CreateDb(TenantA);
        var repo = new WebhookRepository(db, Substitute.For<ITenantHierarchyService>());
        var summary = await repo.GetAnalyticsSummaryAsync(sub.Id, CancellationToken.None);

        summary.TotalEvents.Should().Be(5);
        summary.DeliveredEvents.Should().Be(2);
        summary.DeadLetteredCount.Should().Be(1);
        summary.RetryingCount.Should().Be(1);
        summary.FailedEvents.Should().Be(2);
    }

    [Fact]
    public async Task WebhookRetryJob_CompetingWorkersDeliverOncePerDueRow()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var sub = CreateSubscription(TenantA);
        var log = CreateDeliveryLog(
            sub,
            DeliveryStatus.Retrying,
            nextRetryAt: DateTime.UtcNow.AddSeconds(-10),
            attemptNumber: 1,
            maxAttempts: 4
        );
        await harness.SeedAsync(sub, log);

        var deliveryCalls = 0;
        var engine = Substitute.For<IWebhookDeliveryEngine>();
        engine
            .DeliverAsync(
                Arg.Any<WebhookSubscription>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async _ =>
            {
                Interlocked.Increment(ref deliveryCalls);
                await Task.Delay(50);
                return new WebhookDeliveryLog
                {
                    HttpStatusCode = 200,
                    IsSuccess = true,
                    LatencyMs = 25,
                    ResponseBody = "ok",
                };
            });

        // Omit IDistributedLock to verify the inner SQL atomic claim prevents double delivery even
        // when two workers race past an expired/unavailable outer distributed lock.
        using var provider1 = harness.BuildJobProvider(engine, distributedLock: null);
        using var provider2 = harness.BuildJobProvider(engine, distributedLock: null);

        var job1 = new WebhookRetryJob(
            provider1.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<WebhookRetryJob>>()
        );
        var job2 = new WebhookRetryJob(
            provider2.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<WebhookRetryJob>>()
        );

        await Task.WhenAll(job1.ExecuteAsync(), job2.ExecuteAsync());

        deliveryCalls.Should().Be(1);

        await using var verifyDb = harness.CreateDb(tenantId: null);
        var persisted = await verifyDb
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(l => l.Id == log.Id);
        persisted.Status.Should().Be(DeliveryStatus.Delivered);
        persisted.NextRetryAt.Should().BeNull();
        persisted.AttemptNumber.Should().Be(2);

        var persistedSub = await verifyDb
            .WebhookSubscriptions.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(s => s.Id == sub.Id);
        persistedSub.SuccessfulDeliveries.Should().Be(1);
        persistedSub.ConsecutiveFailures.Should().Be(0);
    }

    [Fact]
    public async Task WebhookRetryJob_SkipsExecutionWhenDistributedLockIsHeld()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var sub = CreateSubscription(TenantA);
        var log = CreateDeliveryLog(
            sub,
            DeliveryStatus.Retrying,
            nextRetryAt: DateTime.UtcNow.AddSeconds(-10),
            attemptNumber: 1,
            maxAttempts: 4
        );
        await harness.SeedAsync(sub, log);

        var distributedLock = Substitute.For<IDistributedLock>();
        distributedLock
            .TryAcquireAsync(
                WebhookRetryJob.DispatchLockKey,
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((IAsyncDisposable?)null);

        var engine = Substitute.For<IWebhookDeliveryEngine>();
        using var provider = harness.BuildJobProvider(engine, distributedLock);
        var job = new WebhookRetryJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<WebhookRetryJob>>()
        );

        await job.ExecuteAsync();

        await engine
            .DidNotReceive()
            .DeliverAsync(
                Arg.Any<WebhookSubscription>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(410)]
    [InlineData(422)]
    public async Task WebhookRetryJob_NonRetryable4xxDeadLettersImmediatelyAndLogsHostOnly(
        int statusCode
    )
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        const string secretQuery = "super-secret-query-token-value";
        var sub = CreateSubscription(
            TenantA,
            url: $"https://hooks.example.com/ingest?token={secretQuery}"
        );
        var log = CreateDeliveryLog(
            sub,
            DeliveryStatus.Retrying,
            nextRetryAt: DateTime.UtcNow.AddSeconds(-10),
            attemptNumber: 1,
            maxAttempts: 4
        );
        await harness.SeedAsync(sub, log);

        var engine = Substitute.For<IWebhookDeliveryEngine>();
        engine
            .DeliverAsync(
                Arg.Any<WebhookSubscription>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebhookDeliveryLog
                {
                    HttpStatusCode = statusCode,
                    IsSuccess = false,
                    LatencyMs = 40,
                    ResponseBody = "client error",
                }
            );

        var logger = new CapturingLogger<WebhookRetryJob>();
        using var provider = harness.BuildJobProvider(engine, distributedLock: null);
        var job = new WebhookRetryJob(provider.GetRequiredService<IServiceScopeFactory>(), logger);

        await job.ExecuteAsync();

        await using var verifyDb = harness.CreateDb(tenantId: null);
        var persisted = await verifyDb
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(l => l.Id == log.Id);
        persisted.Status.Should().Be(DeliveryStatus.DeadLettered);
        persisted.NextRetryAt.Should().BeNull();
        persisted.AttemptNumber.Should().Be(2);

        logger.Messages.Should().Contain(m => m.Contains("https://hooks.example.com", StringComparison.Ordinal));
        logger.Messages.Should().NotContain(m => m.Contains(secretQuery, StringComparison.Ordinal));
    }

    [Fact]
    public async Task WebhookRetryJob_429HonorsBoundedRetryAfter()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var sub = CreateSubscription(TenantA);
        var log = CreateDeliveryLog(
            sub,
            DeliveryStatus.Retrying,
            nextRetryAt: DateTime.UtcNow.AddSeconds(-10),
            attemptNumber: 1,
            maxAttempts: 4
        );
        await harness.SeedAsync(sub, log);

        var engine = Substitute.For<IWebhookDeliveryEngine>();
        engine
            .DeliverAsync(
                Arg.Any<WebhookSubscription>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebhookDeliveryLog
                {
                    HttpStatusCode = 429,
                    IsSuccess = false,
                    LatencyMs = 15,
                    RetryAfterHint = TimeSpan.FromSeconds(180),
                }
            );

        var before = DateTime.UtcNow;
        using var provider = harness.BuildJobProvider(engine, distributedLock: null);
        var job = new WebhookRetryJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<WebhookRetryJob>>()
        );

        await job.ExecuteAsync();

        await using var verifyDb = harness.CreateDb(tenantId: null);
        var persisted = await verifyDb
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(l => l.Id == log.Id);
        persisted.Status.Should().Be(DeliveryStatus.Retrying);
        persisted.NextRetryAt.Should().NotBeNull();
        Assert.InRange(
            persisted.NextRetryAt!.Value,
            before.AddSeconds(175),
            before.AddSeconds(210)
        );
    }

    [Fact]
    public async Task WebhookRetryJob_SsrfBlockedDeadLettersImmediately()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var sub = CreateSubscription(TenantA);
        var log = CreateDeliveryLog(
            sub,
            DeliveryStatus.Retrying,
            nextRetryAt: DateTime.UtcNow.AddSeconds(-10),
            attemptNumber: 1,
            maxAttempts: 4
        );
        await harness.SeedAsync(sub, log);

        var engine = Substitute.For<IWebhookDeliveryEngine>();
        engine
            .DeliverAsync(
                Arg.Any<WebhookSubscription>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebhookDeliveryLog
                {
                    HttpStatusCode = 0,
                    IsSuccess = false,
                    ErrorMessage = "URL blocked: private/internal addresses are not allowed.",
                }
            );

        using var provider = harness.BuildJobProvider(engine, distributedLock: null);
        var job = new WebhookRetryJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<WebhookRetryJob>>()
        );

        await job.ExecuteAsync();

        await using var verifyDb = harness.CreateDb(tenantId: null);
        var persisted = await verifyDb
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(l => l.Id == log.Id);
        persisted.Status.Should().Be(DeliveryStatus.DeadLettered);
        persisted.NextRetryAt.Should().BeNull();
    }

    [Fact]
    public async Task ReplayDeadLetterHandlers_ReturnConflictWhenSubscriptionInactive()
    {
        var inactiveSub = CreateSubscription(TenantA, isActive: false);
        var log = CreateDeliveryLog(inactiveSub, DeliveryStatus.DeadLettered, null, 4, 4);

        var repo = Substitute.For<IWebhookRepository>();
        repo.GetByIdAsync(inactiveSub.Id, Arg.Any<CancellationToken>()).Returns(inactiveSub);
        repo.GetDeliveryLogByIdAsync(log.Id, Arg.Any<CancellationToken>()).Returns(log);

        var uow = Substitute.For<IWebhookUnitOfWork>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc_log").Returns(log.Id);
        idEnc.TryDecrypt("enc_sub").Returns(inactiveSub.Id);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);

        var singleHandler = new ReplayDeadLetterCommandHandler(
            repo,
            uow,
            idEnc,
            caller,
            localizer,
            Substitute.For<ILogger<ReplayDeadLetterCommandHandler>>()
        );
        var allHandler = new ReplayAllDeadLettersCommandHandler(
            repo,
            uow,
            idEnc,
            caller,
            localizer,
            Substitute.For<ILogger<ReplayAllDeadLettersCommandHandler>>()
        );

        var singleResult = await singleHandler.Handle(
            new ReplayDeadLetterCommand("enc_log"),
            CancellationToken.None
        );
        var allResult = await allHandler.Handle(
            new ReplayAllDeadLettersCommand("enc_sub"),
            CancellationToken.None
        );

        singleResult.IsSuccess.Should().BeFalse();
        singleResult.Error.Code.Should().Be("Webhook.SubscriptionInactive");
        singleResult.Error.Type.Should().Be(ErrorType.Conflict);

        allResult.IsSuccess.Should().BeFalse();
        allResult.Error.Code.Should().Be("Webhook.SubscriptionInactive");
        allResult.Error.Type.Should().Be(ErrorType.Conflict);

        await repo.DidNotReceive().UpdateDeliveryLogAsync(Arg.Any<WebhookDeliveryLog>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReplayDeadLetterHandlers_RejectUnsafeUrlAndQueueValidActiveSubscription()
    {
        var unsafeSub = CreateSubscription(TenantA, url: "https://127.0.0.1/internal", isActive: true);
        var unsafeLog = CreateDeliveryLog(unsafeSub, DeliveryStatus.DeadLettered, null, 4, 4);

        var activeSub = CreateSubscription(TenantA, url: "https://hooks.example.com/ok", isActive: true);
        var activeLog = CreateDeliveryLog(activeSub, DeliveryStatus.DeadLettered, null, 4, 4);

        var repo = Substitute.For<IWebhookRepository>();
        repo.GetByIdAsync(unsafeSub.Id, Arg.Any<CancellationToken>()).Returns(unsafeSub);
        repo.GetDeliveryLogByIdAsync(unsafeLog.Id, Arg.Any<CancellationToken>()).Returns(unsafeLog);
        repo.GetByIdAsync(activeSub.Id, Arg.Any<CancellationToken>()).Returns(activeSub);
        repo.GetDeliveryLogByIdAsync(activeLog.Id, Arg.Any<CancellationToken>()).Returns(activeLog);
        repo.GetAllDeadLettersAsync(activeSub.Id, Arg.Any<CancellationToken>())
            .Returns([activeLog]);

        var uow = Substitute.For<IWebhookUnitOfWork>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc_unsafe_log").Returns(unsafeLog.Id);
        idEnc.TryDecrypt("enc_unsafe_sub").Returns(unsafeSub.Id);
        idEnc.TryDecrypt("enc_active_log").Returns(activeLog.Id);
        idEnc.TryDecrypt("enc_active_sub").Returns(activeSub.Id);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);

        var singleHandler = new ReplayDeadLetterCommandHandler(
            repo,
            uow,
            idEnc,
            caller,
            localizer,
            Substitute.For<ILogger<ReplayDeadLetterCommandHandler>>()
        );
        var allHandler = new ReplayAllDeadLettersCommandHandler(
            repo,
            uow,
            idEnc,
            caller,
            localizer,
            Substitute.For<ILogger<ReplayAllDeadLettersCommandHandler>>()
        );

        var unsafeSingle = await singleHandler.Handle(
            new ReplayDeadLetterCommand("enc_unsafe_log"),
            CancellationToken.None
        );
        var unsafeAll = await allHandler.Handle(
            new ReplayAllDeadLettersCommand("enc_unsafe_sub"),
            CancellationToken.None
        );
        unsafeSingle.IsSuccess.Should().BeFalse();
        unsafeSingle.Error.Code.Should().Be("Webhook.InvalidUrl");
        unsafeAll.IsSuccess.Should().BeFalse();
        unsafeAll.Error.Code.Should().Be("Webhook.InvalidUrl");

        var okSingle = await singleHandler.Handle(
            new ReplayDeadLetterCommand("enc_active_log"),
            CancellationToken.None
        );
        okSingle.IsSuccess.Should().BeTrue();
        activeLog.Status.Should().Be(DeliveryStatus.Retrying);
        activeLog.AttemptNumber.Should().Be(0);
        activeLog.NextRetryAt.Should().NotBeNull();
    }

    [Fact]
    public async Task TryCompleteRetryAsync_RejectsStaleLeaseOwnerWithoutOverwritingFinalizedRow()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var sub = CreateSubscription(TenantA);
        var t0 = DateTime.UtcNow;
        var log = CreateDeliveryLog(
            sub,
            DeliveryStatus.Retrying,
            nextRetryAt: t0.AddSeconds(-5),
            attemptNumber: 1,
            maxAttempts: 4
        );
        await harness.SeedAsync(sub, log);

        await using var db1 = harness.CreateDb(tenantId: null);
        await using var db2 = harness.CreateDb(tenantId: null);
        var hierarchy = Substitute.For<ITenantHierarchyService>();
        var repo1 = new WebhookRepository(db1, hierarchy);
        var repo2 = new WebhookRepository(db2, hierarchy);

        var lease1 = t0.Add(WebhookRetryPolicy.ClaimLeaseDuration);
        var lease2 = lease1.AddMinutes(2);
        (await repo1.TryClaimRetryAsync(log.Id, t0, lease1)).Should().BeTrue();
        (await repo2.TryClaimRetryAsync(log.Id, lease1.AddSeconds(1), lease2)).Should().BeTrue();

        var worker2Outcome = CreateDeliveryLog(
            sub,
            DeliveryStatus.Delivered,
            nextRetryAt: null,
            attemptNumber: 2,
            maxAttempts: 4,
            isSuccess: true,
            latencyMs: 30
        );
        worker2Outcome.Id = log.Id;
        (await repo2.TryCompleteRetryAsync(worker2Outcome, lease2)).Should().BeTrue();

        var staleWorker1Outcome = CreateDeliveryLog(
            sub,
            DeliveryStatus.DeadLettered,
            nextRetryAt: null,
            attemptNumber: 2,
            maxAttempts: 4,
            isSuccess: false,
            latencyMs: 999
        );
        staleWorker1Outcome.Id = log.Id;
        (await repo1.TryCompleteRetryAsync(staleWorker1Outcome, lease1)).Should().BeFalse();

        await using var verifyDb = harness.CreateDb(tenantId: null);
        var persisted = await verifyDb
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(l => l.Id == log.Id);
        persisted.Status.Should().Be(DeliveryStatus.Delivered);
        persisted.IsSuccess.Should().BeTrue();
        persisted.NextRetryAt.Should().BeNull();
    }

    [Fact]
    public async Task WebhookRetryJob_CompletesTenantWebhookUnderEnforcedRlsWithoutViolation()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var sub = CreateSubscription(TenantA);
        var log = CreateDeliveryLog(
            sub,
            DeliveryStatus.Retrying,
            nextRetryAt: DateTime.UtcNow.AddSeconds(-10),
            attemptNumber: 1,
            maxAttempts: 4
        );
        await harness.SeedAsync(sub, log);

        var engine = Substitute.For<IWebhookDeliveryEngine>();
        engine
            .DeliverAsync(
                Arg.Any<WebhookSubscription>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebhookDeliveryLog
                {
                    HttpStatusCode = 400,
                    IsSuccess = false,
                    LatencyMs = 20,
                    ResponseBody = "bad request",
                }
            );

        using var provider = harness.BuildJobProvider(
            engine,
            distributedLock: null,
            enableRlsWriteGuardEnforce: true
        );
        var job = new WebhookRetryJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<WebhookRetryJob>>()
        );

        await job.ExecuteAsync();

        await using var verifyDb = harness.CreateDb(tenantId: null);
        var persisted = await verifyDb
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(l => l.Id == log.Id);
        persisted.Status.Should().Be(DeliveryStatus.DeadLettered);
        persisted.NextRetryAt.Should().BeNull();

        var persistedSub = await verifyDb
            .WebhookSubscriptions.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(s => s.Id == sub.Id);
        persistedSub.FailedDeliveries.Should().Be(1);
        persistedSub.ConsecutiveFailures.Should().Be(1);
    }

    [Fact]
    public async Task WebhookRetryJob_ItemExceptionDoesNotPoisonRemainingBatchItems()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var sub = CreateSubscription(TenantA);
        var now = DateTime.UtcNow;
        var failingLog = CreateDeliveryLog(
            sub,
            DeliveryStatus.Retrying,
            nextRetryAt: now.AddSeconds(-20),
            attemptNumber: 1,
            maxAttempts: 4
        );
        var healthyLog = CreateDeliveryLog(
            sub,
            DeliveryStatus.Retrying,
            nextRetryAt: now.AddSeconds(-10),
            attemptNumber: 1,
            maxAttempts: 4
        );
        await harness.SeedAsync(sub, failingLog, healthyLog);

        var engine = Substitute.For<IWebhookDeliveryEngine>();
        engine
            .DeliverAsync(
                Arg.Any<WebhookSubscription>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                failingLog.EventDeliveryId,
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns<WebhookDeliveryLog>(_ => throw new InvalidOperationException("boom"));
        engine
            .DeliverAsync(
                Arg.Any<WebhookSubscription>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                healthyLog.EventDeliveryId,
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebhookDeliveryLog
                {
                    HttpStatusCode = 200,
                    IsSuccess = true,
                    LatencyMs = 15,
                    ResponseBody = "ok",
                }
            );

        using var provider = harness.BuildJobProvider(
            engine,
            distributedLock: null,
            enableRlsWriteGuardEnforce: true
        );
        var job = new WebhookRetryJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<ILogger<WebhookRetryJob>>()
        );

        await job.ExecuteAsync();

        await using var verifyDb = harness.CreateDb(tenantId: null);
        var persistedHealthy = await verifyDb
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(l => l.Id == healthyLog.Id);
        persistedHealthy.Status.Should().Be(DeliveryStatus.Delivered);
    }

    [Fact]
    public async Task GetAllDeadLettersAsync_CapsResultsInSqlAtOneHundredOldestFirst()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var sub = CreateSubscription(TenantA);
        var baseUtc = DateTime.UtcNow.AddHours(-2);
        var logs = Enumerable
            .Range(0, 105)
            .Select(i =>
                CreateDeliveryLog(
                    sub,
                    DeliveryStatus.DeadLettered,
                    nextRetryAt: null,
                    attemptNumber: 4,
                    maxAttempts: 4,
                    createdAt: baseUtc.AddSeconds(i)
                )
            )
            .ToArray();
        await harness.SeedAsync(sub, logs);

        await using var db = harness.CreateDb(TenantA);
        var repo = new WebhookRepository(db, Substitute.For<ITenantHierarchyService>());
        var fetched = await repo.GetAllDeadLettersAsync(sub.Id, CancellationToken.None);

        fetched.Should().HaveCount(100);
        fetched[0].CreatedAt.Should().Be(baseUtc);
        fetched[^1].CreatedAt.Should().Be(baseUtc.AddSeconds(99));
    }

    [Fact]
    public async Task GetActiveByEventAsync_MatchesEventTypeCaseInsensitively()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var mixedCaseSub = CreateSubscription(TenantA);
        mixedCaseSub.Events = ["User.Created"];
        await harness.SeedAsync(mixedCaseSub);

        await using var db = harness.CreateDb(tenantId: null);
        var repo = new WebhookRepository(db, Substitute.For<ITenantHierarchyService>());
        var matches = await repo.GetActiveByEventAsync("user.created", CancellationToken.None);

        matches.Should().ContainSingle();
        matches[0].Id.Should().Be(mixedCaseSub.Id);
    }

    [Fact]
    public async Task WebhookRetryJobNormalizesClaimUtcToWholeMillisecondsAndWebhookServiceClampsLongLastDeliveryStatus()
    {
        var sub = CreateSubscription(TenantA);
        var dueLog = CreateDeliveryLog(
            sub,
            DeliveryStatus.Retrying,
            DateTime.UtcNow.AddSeconds(-5),
            1,
            3
        );

        DateTime? observedClaimUtc = null;
        DateTime? observedLeaseUntilUtc = null;
        var repo = Substitute.For<IWebhookRepository>();
        repo.GetDueRetriesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([dueLog]);
        repo.TryClaimRetryAsync(
                dueLog.Id,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                observedClaimUtc = ci.ArgAt<DateTime>(1);
                observedLeaseUntilUtc = ci.ArgAt<DateTime>(2);
                return false;
            });

        var services = new ServiceCollection()
            .AddScoped(_ => repo)
            .AddScoped(_ => Substitute.For<IWebhookDeliveryEngine>());
        using var sp = services.BuildServiceProvider();

        var job = new WebhookRetryJob(
            sp.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<WebhookRetryJob>.Instance
        );
        await job.ExecuteAsync(CancellationToken.None);

        observedClaimUtc.Should().NotBeNull();
        observedLeaseUntilUtc.Should().NotBeNull();
        (observedClaimUtc!.Value.Ticks % TimeSpan.TicksPerMillisecond).Should().Be(0);
        (observedLeaseUntilUtc!.Value.Ticks % TimeSpan.TicksPerMillisecond).Should().Be(0);

        // WebhookService sync fallback clamps long LastDeliveryStatus <= 200 chars (WebhookSubscriptionConfiguration MaxLength).
        var longError = new string('e', 500);
        var svcRepo = Substitute.For<IWebhookRepository>();
        svcRepo.GetActiveByEventAsync("customer_account.created", Arg.Any<CancellationToken>())
            .Returns([sub]);
        var svcEngine = Substitute.For<IWebhookDeliveryEngine>();
        svcEngine
            .DeliverAsync(
                sub,
                "customer_account.created",
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                1,
                TenantA,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebhookDeliveryLog
                {
                    Id = Guid.NewGuid(),
                    SubscriptionId = sub.Id,
                    TenantId = sub.TenantId,
                    EventType = "customer_account.created",
                    IsSuccess = false,
                    HttpStatusCode = 0,
                    ErrorMessage = longError,
                    CreatedAt = DateTime.UtcNow,
                }
            );
        var svcProvider = new ServiceCollection()
            .AddScoped(_ => svcRepo)
            .AddScoped(_ => Substitute.For<IWebhookUnitOfWork>())
            .BuildServiceProvider();
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Microsoft.Extensions.Hosting.Environments.Production);
        var svc = new WebhookService(
            svcProvider.GetRequiredService<IServiceScopeFactory>(),
            svcEngine,
            env,
            NullLogger<WebhookService>.Instance,
            Microsoft.Extensions.Options.Options.Create(
                new WebhookDispatchOptions { DeferCommandDeliveryToBackground = false }
            )
        );
        await svc.DispatchAsync(
            "customer_account.created",
            new { id = "c_1" },
            TenantA,
            CancellationToken.None
        );

        sub.LastDeliveryStatus.Should().NotBeNull();
        sub.LastDeliveryStatus!.Length.Should().Be(200);
    }

    private static WebhookSubscription CreateSubscription(
        Guid tenantId,
        string url = "https://hooks.example.com/events",
        bool isActive = true
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Scope = WebhookScope.TenantOnly,
            Url = url,
            Events = ["customer_account.created"],
            Secret = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
            IsActive = isActive,
            MaxRetries = 3,
            MaxConsecutiveFailures = 10,
        };

    private static WebhookDeliveryLog CreateDeliveryLog(
        WebhookSubscription sub,
        DeliveryStatus status,
        DateTime? nextRetryAt,
        int attemptNumber,
        int maxAttempts,
        bool isSuccess = false,
        double latencyMs = 10,
        DateTime? createdAt = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            SubscriptionId = sub.Id,
            TenantId = sub.TenantId,
            EventDeliveryId = Guid.NewGuid(),
            EventTenantId = sub.TenantId,
            EventType = "customer_account.created",
            PayloadJson = "{\"event\":\"customer_account.created\"}",
            RequestUrl = sub.Url,
            Status = status,
            NextRetryAt = nextRetryAt,
            AttemptNumber = attemptNumber,
            MaxAttempts = maxAttempts,
            IsSuccess = isSuccess,
            LatencyMs = latencyMs,
            CreatedAt = createdAt ?? DateTime.UtcNow,
        };

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Messages.Enqueue(formatter(state, exception));
    }

    private sealed class SqliteIntegrationsHarness : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;

        private SqliteIntegrationsHarness(SqliteConnection connection)
        {
            _connection = connection;
        }

        public static async Task<SqliteIntegrationsHarness> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var harness = new SqliteIntegrationsHarness(connection);
            await using var db = harness.CreateDb(tenantId: null);
            await db.Database.EnsureCreatedAsync();
            return harness;
        }

        public TestIntegrationsDbContext CreateDb(
            Guid? tenantId,
            TenantWriteGuardInterceptor? rlsWriteGuard = null
        )
        {
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns(tenantId);
            var builder = new DbContextOptionsBuilder<TestIntegrationsDbContext>()
                .UseSqlite(_connection);
            if (rlsWriteGuard is not null)
                builder.AddInterceptors(rlsWriteGuard);
            return new TestIntegrationsDbContext(
                builder.Options,
                new DatabaseOptions(),
                currentUser
            );
        }

        public async Task SeedAsync(WebhookSubscription sub, params WebhookDeliveryLog[] logs)
        {
            await using var db = CreateDb(sub.TenantId);
            db.WebhookSubscriptions.Add(sub);
            db.WebhookDeliveryLogs.AddRange(logs);
            await db.SaveChangesAsync();
        }

        public ServiceProvider BuildJobProvider(
            IWebhookDeliveryEngine engine,
            IDistributedLock? distributedLock,
            bool enableRlsWriteGuardEnforce = false
        )
        {
            var services = new ServiceCollection();
            var elevationScope = new RlsElevationScope();
            services.AddSingleton<IRlsElevationScope>(elevationScope);
            if (enableRlsWriteGuardEnforce)
            {
                var rlsOptions = Microsoft.Extensions.Options.Options.Create(
                    new RowLevelSecurityOptions { EnforcementMode = RlsEnforcementMode.Enforce }
                );
                services.AddScoped<IntegrationsDbContext>(_ =>
                {
                    var unauthenticatedUser = FakeCurrentUser.Anonymous();
                    var accessor = new RlsSessionContextAccessor(
                        unauthenticatedUser,
                        elevationScope
                    );
                    var interceptor = new TenantWriteGuardInterceptor(
                        accessor,
                        rlsOptions,
                        NullLogger<TenantWriteGuardInterceptor>.Instance
                    );
                    return CreateDb(tenantId: null, interceptor);
                });
            }
            else
            {
                services.AddScoped<IntegrationsDbContext>(_ => CreateDb(tenantId: null));
            }
            services.AddScoped<ITenantHierarchyService>(_ =>
                Substitute.For<ITenantHierarchyService>()
            );
            services.AddScoped<IWebhookRepository>(sp => new WebhookRepository(
                sp.GetRequiredService<IntegrationsDbContext>(),
                sp.GetRequiredService<ITenantHierarchyService>(),
                sp.GetRequiredService<IRlsElevationScope>()
            ));
            services.AddScoped<IntegrationsUnitOfWork>(sp =>
                new IntegrationsUnitOfWork(sp.GetRequiredService<IntegrationsDbContext>())
            );
            services.AddScoped<IWebhookUnitOfWork>(sp =>
                sp.GetRequiredService<IntegrationsUnitOfWork>()
            );
            services.AddScoped<IUnitOfWork>(sp =>
                sp.GetRequiredService<IntegrationsUnitOfWork>()
            );
            services.AddSingleton(engine);
            if (distributedLock is not null)
                services.AddSingleton(distributedLock);

            return services.BuildServiceProvider();
        }

        public async ValueTask DisposeAsync()
        {
            await _connection.DisposeAsync();
        }
    }

    private sealed class TestIntegrationsDbContext : IntegrationsDbContext
    {
        public TestIntegrationsDbContext(
            DbContextOptions<TestIntegrationsDbContext> options,
            DatabaseOptions databaseOptions,
            ICurrentUser? currentUser = null
        )
            : base(options, databaseOptions, currentUser) { }
    }
}
