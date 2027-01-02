using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Features.Webhooks.Queries;
using Core.Application.Localization;
using Core.Application.Services;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Core.Application.Tests.Features.Webhooks;

/// <summary>
/// Unit and SQLite isolation tests for webhook dashboard summary enrichment,
/// recent cross-endpoint deliveries, redacted audit timelines, and sample payloads.
/// </summary>
public sealed class WebhookDashboardObservabilityTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private static IIdEncryptionService BuildIdEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("D"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var id) ? id : null);
        return enc;
    }

    private static ICurrentUser BuildTenantCaller(Guid tenantId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.IsSystemProtectedUser.Returns(false);
        user.TenantId.Returns(tenantId);
        user.ClaimTenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        return user;
    }

    [Fact]
    public async Task DashboardSummaryComputesTotalSubscriptionsP95AndHonestDeltas()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var subId = Guid.NewGuid();
        var sub = new WebhookSubscription
        {
            Id = subId,
            TenantId = TenantA,
            Name = "Ops Hook",
            Url = "https://hooks.example.invalid/events?token=secret",
            Events = ["invoice.paid", "payment.failed", "user.created"],
            IsActive = true,
            Environment = WebhookEnvironment.Production,
        };
        repo.GetAllByTenantAsync(TenantA, Arg.Any<CancellationToken>()).Returns([sub]);

        var utcNow = DateTime.UtcNow;
        var prevTime = utcNow.AddDays(-35);
        var logs = new List<WebhookDashboardLogRow>
        {
            new(subId, utcNow.AddHours(-1), true, DeliveryStatus.Delivered, 100),
            new(subId, utcNow.AddHours(-2), true, DeliveryStatus.Delivered, 200),
            new(subId, utcNow.AddHours(-3), true, DeliveryStatus.Delivered, 300),
            new(subId, utcNow.AddHours(-4), false, DeliveryStatus.Failed, 500),
            // Previous equal window: 1 success, 1 failed => 50% success rate, 1 failed.
            new(subId, prevTime, true, DeliveryStatus.Delivered, 150),
            new(subId, prevTime.AddHours(1), false, DeliveryStatus.DeadLettered, 250),
        };
        repo.GetDashboardLogMetricsAsync(
                TenantA,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(logs);

        var handler = new GetWebhookDashboardSummaryQueryHandler(
            repo,
            BuildIdEncryption(),
            BuildTenantCaller(TenantA)
        );
        var result = await handler.Handle(
            new GetWebhookDashboardSummaryQuery(Days: 30),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var dto = result.Value;
        dto.TotalEventSubscriptions.Should().Be(3);
        dto.P95LatencyMs.Should().Be(500);
        dto.SuccessRatePct.Should().Be(75.0);
        dto.SuccessRateDeltaPp.Should().Be(25.0);
        dto.FailedDeltaPct.Should().Be(0.0);
        dto.ActiveEndpointsDelta.Should().BeNull();
        dto.TopEndpoints[0].UrlHost.Should().Be("https://hooks.example.invalid");
    }

    [Fact]
    public async Task DashboardSummaryReturnsNullDeltasWhenBaselineIsZero()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var subId = Guid.NewGuid();
        repo.GetAllByTenantAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns([
                new WebhookSubscription
                {
                    Id = subId,
                    TenantId = TenantA,
                    Url = "https://hooks.example.invalid/new",
                    Events = ["invoice.created"],
                    IsActive = true,
                },
            ]);
        repo.GetDashboardLogMetricsAsync(
                TenantA,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new WebhookDashboardLogRow(
                    subId,
                    DateTime.UtcNow.AddHours(-1),
                    false,
                    DeliveryStatus.Failed,
                    120
                ),
            ]);

        var handler = new GetWebhookDashboardSummaryQueryHandler(
            repo,
            BuildIdEncryption(),
            BuildTenantCaller(TenantA)
        );
        var result = await handler.Handle(
            new GetWebhookDashboardSummaryQuery(Days: 30),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.DeltaPct.Should().BeNull();
        result.Value.SuccessRateDeltaPp.Should().BeNull();
        result.Value.FailedDeltaPct.Should().BeNull();
        result.Value.ActiveEndpointsDelta.Should().BeNull();
    }

    [Fact]
    public async Task RecentDeliveriesValidatesInputsStripsOriginAndOmitsSensitiveFields()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(TenantA, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var rowId = Guid.NewGuid();
        var subId = Guid.NewGuid();
        repo.GetRecentDeliveriesAsync(
                TenantA,
                "failed",
                100,
                WebhookEnvironment.Staging,
                Arg.Any<CancellationToken>()
            )
            .Returns((
                [
                    new WebhookRecentDeliveryRow(
                        rowId,
                        subId,
                        "Billing Hook",
                        "https://user:pass@hooks.example.invalid:8443/v1/cb?sig=secret#frag",
                        "invoice.failed",
                        DeliveryStatus.DeadLettered,
                        502,
                        3,
                        3,
                        184.66,
                        false,
                        "Bad gateway",
                        DateTime.UtcNow
                    ),
                ],
                1
            ));

        var handler = new GetRecentWebhookDeliveriesQueryHandler(
            repo,
            BuildIdEncryption(),
            BuildTenantCaller(TenantA),
            featureChecker
        );

        var badStatus = await handler.Handle(
            new GetRecentWebhookDeliveriesQuery(Status: "bogus"),
            CancellationToken.None
        );
        badStatus.IsSuccess.Should().BeFalse();
        badStatus.Error.Code.Should().Be("Webhook.InvalidDeliveryStatus");

        var badEnv = await handler.Handle(
            new GetRecentWebhookDeliveriesQuery(Environment: "1"),
            CancellationToken.None
        );
        badEnv.IsSuccess.Should().BeFalse();
        badEnv.Error.Code.Should().Be("Webhook.InvalidEnvironment");

        var ok = await handler.Handle(
            new GetRecentWebhookDeliveriesQuery(
                Status: " FAILED ",
                Limit: 500,
                Environment: "Staging"
            ),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        ok.Value.TotalCount.Should().Be(1);
        var item = ok.Value.Items[0];
        item.EndpointUrlHost.Should().Be("https://hooks.example.invalid:8443");
        item.LatencyMs.Should().Be(184.7);
        item.Status.Should().Be("DeadLettered");

        // Confirm zero payload, headers, or response-body fields exist on the DTO contract.
        var propNames = typeof(WebhookRecentDeliveryDto)
            .GetProperties()
            .Select(static p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        propNames.Should().NotContain("PayloadJson");
        propNames.Should().NotContain("RequestHeaders");
        propNames.Should().NotContain("ResponseBody");
        propNames.Should().NotContain("RequestUrl");

        featureChecker
            .IsEnabledAsync(TenantA, "Integrations.Webhooks.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        var disabled = await handler.Handle(
            new GetRecentWebhookDeliveriesQuery(),
            CancellationToken.None
        );
        disabled.IsSuccess.Should().BeFalse();
        disabled.Error.Code.Should().Be("Feature.Disabled");
    }

    [Fact]
    public async Task AuditTimelineEnforcesTenantIsolationPlatformNullScopeAndRedaction()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var auditRepo = Substitute.For<IAuditLogRepository>();
        var tenantSubId = Guid.NewGuid();
        var platformSubId = Guid.NewGuid();
        var logId = Guid.NewGuid();

        repo.GetByIdAsync(tenantSubId, Arg.Any<CancellationToken>())
            .Returns(
                new WebhookSubscription
                {
                    Id = tenantSubId,
                    TenantId = TenantA,
                    Scope = WebhookScope.TenantOnly,
                    Url = "https://hooks.example.invalid/a",
                }
            );
        repo.GetByIdAsync(platformSubId, Arg.Any<CancellationToken>())
            .Returns(
                new WebhookSubscription
                {
                    Id = platformSubId,
                    TenantId = null,
                    Scope = WebhookScope.PlatformOnly,
                    Url = "https://hooks.example.invalid/global",
                }
            );

        auditRepo
            .GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PagedResult<AuditLog>(
                    [
                        new AuditLog
                        {
                            Id = logId,
                            TenantId = TenantA,
                            EventType = "Webhook.RetryPolicyUpdated",
                            Username = "Ahmed Mansour",
                            ChangedProperties =
                                "TimeoutSeconds, Secret, PreviousSecret, Url, OwnerEmail, MaxRetries",
                            OldValues = "{\"secret\":\"whsec_should_never_leak\"}",
                            NewValues = "{\"email\":\"private@example.invalid\"}",
                            Timestamp = DateTime.UtcNow,
                        },
                    ],
                    1,
                    1,
                    20
                )
            );

        var enc = BuildIdEncryption();
        var tenantHandler = new GetWebhookAuditTimelineQueryHandler(
            repo,
            enc,
            BuildTenantCaller(TenantA),
            auditRepo
        );

        var invalidId = await tenantHandler.Handle(
            new GetWebhookAuditTimelineQuery("not-a-guid"),
            CancellationToken.None
        );
        invalidId.IsSuccess.Should().BeFalse();
        invalidId.Error.Code.Should().Be("Webhook.NotFound");

        var crossTenant = await new GetWebhookAuditTimelineQueryHandler(
            repo,
            enc,
            BuildTenantCaller(TenantB),
            auditRepo
        ).Handle(new GetWebhookAuditTimelineQuery(tenantSubId.ToString("D")), CancellationToken.None);
        crossTenant.IsSuccess.Should().BeFalse();
        crossTenant.Error.Code.Should().Be("Webhook.NotFound");

        var tenantOk = await tenantHandler.Handle(
            new GetWebhookAuditTimelineQuery(tenantSubId.ToString("D"), Limit: 200),
            CancellationToken.None
        );
        tenantOk.IsSuccess.Should().BeTrue();
        var entry = tenantOk.Value[0];
        entry.ActorName.Should().Be("Ahmed Mansour");
        entry.ActorInitials.Should().Be("AM");
        entry.Details.Should().Be("TimeoutSeconds, MaxRetries");
        entry.Summary.Should().NotContain("whsec_should_never_leak");
        entry.Summary.Should().NotContain("private@example.invalid");

        var platformAdmin = Substitute.For<ICurrentUser>();
        platformAdmin.IsAuthenticated.Returns(true);
        platformAdmin.IsSystemProtectedUser.Returns(true);
        platformAdmin.TenantId.Returns((Guid?)null);
        platformAdmin.ClaimTenantId.Returns((Guid?)null);
        platformAdmin.EffectiveTenantId.Returns((Guid?)null);

        await new GetWebhookAuditTimelineQueryHandler(repo, enc, platformAdmin, auditRepo).Handle(
            new GetWebhookAuditTimelineQuery(platformSubId.ToString("D")),
            CancellationToken.None
        );
        await auditRepo
            .Received()
            .GetPagedAsync(
                Arg.Is<AuditLogFilter>(f => f.TenantIds == null),
                1,
                20,
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData("subscription.created", "Billing")]
    [InlineData("invoice.paid", "Billing")]
    [InlineData("payment.failed", "Billing")]
    [InlineData("user.created", "Identity")]
    [InlineData("tenant.updated", "Tenant")]
    [InlineData("compliance.dsr_completed", "Compliance DSR")]
    [InlineData("custom.event", "Custom")]
    public void EventRegistryPopulatesDeterministicSafeSamplePayloadJson(
        string eventKey,
        string category
    )
    {
        var registry = new WebhookEventRegistry();
        registry.Register(eventKey, category, "Test description");

        var item = registry.GetAll()[0];
        item.SamplePayloadJson.Should().NotBeNullOrWhiteSpace();
        item.SamplePayloadJson!.Should().NotContain("sk_live_");
        item.SamplePayloadJson!.Should().NotContain("whsec_");

        using var doc = JsonDocument.Parse(item.SamplePayloadJson!);
        doc.RootElement.GetProperty("event").GetString().Should().Be(eventKey);
        doc.RootElement.GetProperty("data").ValueKind.Should().Be(JsonValueKind.Object);
    }

    [Fact]
    public async Task WebhookRepositoryGetRecentDeliveriesEnforcesTenantRlsAndNoTracking()
    {
        await using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<TestIntegrationsDbContext>()
            .UseSqlite(conn)
            .Options;

        await using var db = new TestIntegrationsDbContext(
            options,
            new DatabaseOptions(),
            BuildTenantCaller(TenantA)
        );
        await db.Database.EnsureCreatedAsync();

        var subA = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Name = "Tenant A Hook",
            Url = "https://a.example.invalid/hook",
            Events = ["invoice.paid"],
            IsActive = true,
            Environment = WebhookEnvironment.Production,
        };
        var subB = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantB,
            Name = "Tenant B Hook",
            Url = "https://b.example.invalid/hook",
            Events = ["invoice.paid"],
            IsActive = true,
            Environment = WebhookEnvironment.Production,
        };
        var deletedSubA = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Name = "Deleted Tenant A Hook",
            Url = "https://deleted.example.invalid/hook",
            Events = ["invoice.paid"],
            IsActive = false,
            IsDeleted = true,
            Environment = WebhookEnvironment.Production,
        };
        db.WebhookSubscriptions.AddRange(subA, subB, deletedSubA);
        db.WebhookDeliveryLogs.AddRange(
            new WebhookDeliveryLog
            {
                Id = Guid.NewGuid(),
                SubscriptionId = subA.Id,
                TenantId = TenantA,
                EventDeliveryId = Guid.NewGuid(),
                EventType = "invoice.paid",
                PayloadJson = "{\"secret\":\"never\"}",
                RequestUrl = subA.Url,
                Status = DeliveryStatus.Delivered,
                HttpStatusCode = 200,
                AttemptNumber = 1,
                MaxAttempts = 3,
                IsSuccess = true,
                LatencyMs = 42,
                CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            },
            new WebhookDeliveryLog
            {
                Id = Guid.NewGuid(),
                SubscriptionId = subA.Id,
                TenantId = TenantA,
                EventDeliveryId = Guid.NewGuid(),
                EventType = "invoice.failed",
                PayloadJson = "{}",
                RequestUrl = subA.Url,
                Status = DeliveryStatus.Failed,
                HttpStatusCode = 500,
                AttemptNumber = 3,
                MaxAttempts = 3,
                IsSuccess = false,
                LatencyMs = 150,
                CreatedAt = DateTime.UtcNow.AddMinutes(-2),
            },
            new WebhookDeliveryLog
            {
                Id = Guid.NewGuid(),
                SubscriptionId = subB.Id,
                TenantId = TenantB,
                EventDeliveryId = Guid.NewGuid(),
                EventType = "invoice.failed",
                PayloadJson = "{}",
                RequestUrl = subB.Url,
                Status = DeliveryStatus.DeadLettered,
                HttpStatusCode = 503,
                AttemptNumber = 3,
                MaxAttempts = 3,
                IsSuccess = false,
                LatencyMs = 220,
                CreatedAt = DateTime.UtcNow.AddMinutes(-1),
            },
            new WebhookDeliveryLog
            {
                Id = Guid.NewGuid(),
                SubscriptionId = deletedSubA.Id,
                TenantId = TenantA,
                EventDeliveryId = Guid.NewGuid(),
                EventType = "invoice.failed",
                PayloadJson = "{}",
                RequestUrl = deletedSubA.Url,
                Status = DeliveryStatus.Failed,
                HttpStatusCode = 500,
                AttemptNumber = 3,
                MaxAttempts = 3,
                IsSuccess = false,
                LatencyMs = 310,
                CreatedAt = DateTime.UtcNow,
            }
        );
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var repo = new WebhookRepository(
            db,
            Substitute.For<ITenantHierarchyService>(),
            currentUser: BuildTenantCaller(TenantA)
        );
        var (allRows, allTotal) = await repo.GetRecentDeliveriesAsync(TenantA, "all", 20);
        allTotal.Should().Be(2);
        allRows.Should().HaveCount(2);
        allRows.Should().OnlyContain(r => r.SubscriptionId == subA.Id);
        db.ChangeTracker.Entries().Should().BeEmpty();

        var (failedRows, failedTotal) = await repo.GetRecentDeliveriesAsync(TenantA, "failed", 20);
        failedTotal.Should().Be(1);
        failedRows[0].Status.Should().Be(DeliveryStatus.Failed);

        // Fail-closed: non-system user calling with null tenant scope returns empty.
        var (deniedRows, deniedTotal) = await repo.GetRecentDeliveriesAsync(null, "all", 20);
        deniedTotal.Should().Be(0);
        deniedRows.Should().BeEmpty();
    }

    [Fact]
    public async Task RecentDeliveriesEnforcesFlsUnionFallbackAndWildcard()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var subId = Guid.NewGuid();
        var row = new WebhookRecentDeliveryRow(
            Guid.NewGuid(),
            subId,
            "Billing Hook",
            "https://hooks.example.invalid/v1/cb",
            "invoice.failed",
            DeliveryStatus.Failed,
            502,
            2,
            3,
            95.4,
            false,
            "Remote endpoint rejected request",
            DateTime.UtcNow
        );
        repo.GetRecentDeliveriesAsync(
                TenantA,
                "all",
                20,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(([row], 1));

        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        resolver
            .GetRestrictedFieldsAsync("webhooks", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["name", "events"], StringComparer.OrdinalIgnoreCase));
        resolver
            .GetRestrictedFieldsAsync("integrations", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["url"], StringComparer.OrdinalIgnoreCase));

        var enc = BuildIdEncryption();
        var unionResult = await new GetRecentWebhookDeliveriesQueryHandler(
            repo,
            enc,
            BuildTenantCaller(TenantA),
            restrictedFieldsResolver: resolver
        ).Handle(new GetRecentWebhookDeliveriesQuery(), CancellationToken.None);

        unionResult.IsSuccess.Should().BeTrue();
        var masked = unionResult.Value.Items[0];
        masked.EndpointName.Should().BeNull();
        masked.EndpointUrlHost.Should().BeEmpty();
        masked.ErrorMessage.Should().BeNull();
        masked.EventType.Should().BeEmpty();

        // Fallback to ICurrentUser.RestrictedFields when resolver is null.
        var restrictedCaller = BuildTenantCaller(TenantA);
        restrictedCaller.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["webhooks"] = ["totalDeliveries"],
            }
        );
        var fallbackResult = await new GetRecentWebhookDeliveriesQueryHandler(
            repo,
            enc,
            restrictedCaller
        ).Handle(new GetRecentWebhookDeliveriesQuery(), CancellationToken.None);

        fallbackResult.IsSuccess.Should().BeTrue();
        fallbackResult.Value.TotalCount.Should().Be(0);
        fallbackResult.Value.Items.Should().BeEmpty();

        // Empty resolver result still falls back to ICurrentUser.RestrictedFields for non-system callers.
        var emptyResolver = Substitute.For<IRestrictedFieldsResolver>();
        emptyResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        var wildcardCaller = BuildTenantCaller(TenantA);
        wildcardCaller.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["integrations"] = ["*"],
            }
        );
        var wildcardResult = await new GetRecentWebhookDeliveriesQueryHandler(
            repo,
            enc,
            wildcardCaller,
            restrictedFieldsResolver: emptyResolver
        ).Handle(new GetRecentWebhookDeliveriesQuery(), CancellationToken.None);

        wildcardResult.IsSuccess.Should().BeTrue();
        wildcardResult.Value.TotalCount.Should().Be(0);
        wildcardResult.Value.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task DashboardSummaryEnforcesFlsMaskingAndPreventsVolumeOrderingLeak()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var quietSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Name = "Alpha Quiet",
            Description = "Low volume",
            Url = "https://alpha.example.invalid/hook",
            Events = ["invoice.created"],
            IsActive = true,
        };
        var busySub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Name = "Zeta Busy",
            Description = "High volume",
            Url = "https://zeta.example.invalid/hook",
            Events = ["invoice.paid", "payment.failed"],
            IsActive = true,
        };
        repo.GetAllByTenantAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns([busySub, quietSub]);

        var utcNow = DateTime.UtcNow;
        repo.GetDashboardLogMetricsAsync(
                TenantA,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new WebhookDashboardLogRow(
                    busySub.Id,
                    utcNow.AddHours(-1),
                    true,
                    DeliveryStatus.Delivered,
                    120
                ),
                new WebhookDashboardLogRow(
                    busySub.Id,
                    utcNow.AddHours(-2),
                    false,
                    DeliveryStatus.Failed,
                    480
                ),
                new WebhookDashboardLogRow(
                    quietSub.Id,
                    utcNow.AddHours(-3),
                    true,
                    DeliveryStatus.Delivered,
                    60
                ),
            ]);

        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        resolver
            .GetRestrictedFieldsAsync("webhooks", Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(
                    ["description", "events", "totalDeliveries", "p95LatencyMs"],
                    StringComparer.OrdinalIgnoreCase
                )
            );
        resolver
            .GetRestrictedFieldsAsync("integrations", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["url"], StringComparer.OrdinalIgnoreCase));

        var result = await new GetWebhookDashboardSummaryQueryHandler(
            repo,
            BuildIdEncryption(),
            BuildTenantCaller(TenantA),
            restrictedFieldsResolver: resolver
        ).Handle(new GetWebhookDashboardSummaryQuery(Days: 30), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var dto = result.Value;
        dto.TotalEventSubscriptions.Should().Be(0);
        dto.TotalDeliveriesPeriod.Should().Be(0);
        dto.PreviousPeriodDeliveries.Should().Be(0);
        dto.DeltaPct.Should().BeNull();
        dto.DeliveredCount.Should().Be(0);
        dto.FailedCount.Should().Be(0);
        dto.DeadLetteredCount.Should().Be(0);
        dto.RetryingCount.Should().Be(0);
        dto.SuccessRatePct.Should().Be(0.0);
        dto.AvgLatencyMs.Should().Be(0.0);
        dto.P95LatencyMs.Should().Be(0.0);
        dto.SuccessRateDeltaPp.Should().BeNull();
        dto.FailedDeltaPct.Should().BeNull();
        dto.DailyTrend.Should().BeEmpty();
        // Ordered alphabetically by Name when volume is hidden (no ranking leak).
        dto.TopEndpoints[0].Name.Should().Be("Alpha Quiet");
        dto.TopEndpoints[0].Description.Should().BeNull();
        dto.TopEndpoints[0].UrlHost.Should().BeEmpty();
        dto.TopEndpoints[0].DeliveriesInPeriod.Should().Be(0);
        dto.TopEndpoints[0].SharePct.Should().Be(0.0);
        dto.TopEndpoints[0].SuccessRatePct.Should().Be(0.0);
        dto.TopEndpoints[1].Name.Should().Be("Zeta Busy");

        // Field-level "name" + "successRate" restrictions also clear top endpoint name and rate.
        resolver
            .GetRestrictedFieldsAsync("webhooks", Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(["name", "successRate"], StringComparer.OrdinalIgnoreCase)
            );
        resolver
            .GetRestrictedFieldsAsync("integrations", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        var partialResult = await new GetWebhookDashboardSummaryQueryHandler(
            repo,
            BuildIdEncryption(),
            BuildTenantCaller(TenantA),
            restrictedFieldsResolver: resolver
        ).Handle(new GetWebhookDashboardSummaryQuery(Days: 30), CancellationToken.None);

        partialResult.IsSuccess.Should().BeTrue();
        partialResult.Value.SuccessRatePct.Should().Be(0.0);
        partialResult.Value.SuccessRateDeltaPp.Should().BeNull();
        partialResult.Value.TopEndpoints[0].Name.Should().BeNull();
        partialResult.Value.TopEndpoints[0].SuccessRatePct.Should().Be(0.0);
    }

    [Fact]
    public async Task AuditTimelineFiltersRestrictedChangedFieldsAndMasksEmailActor()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var auditRepo = Substitute.For<IAuditLogRepository>();
        var subId = Guid.NewGuid();
        repo.GetByIdAsync(subId, Arg.Any<CancellationToken>())
            .Returns(
                new WebhookSubscription
                {
                    Id = subId,
                    TenantId = TenantA,
                    Scope = WebhookScope.TenantOnly,
                    Url = "https://hooks.example.invalid/a",
                }
            );
        auditRepo
            .GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PagedResult<AuditLog>(
                    [
                        new AuditLog
                        {
                            Id = Guid.NewGuid(),
                            TenantId = TenantA,
                            EventType = "Webhook.Updated",
                            Username = "private@example.invalid",
                            ChangedProperties = "TimeoutSeconds, MaxRetries, Description",
                            Timestamp = DateTime.UtcNow,
                        },
                    ],
                    1,
                    1,
                    20
                )
            );

        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        resolver
            .GetRestrictedFieldsAsync("webhooks", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["timeoutSeconds"], StringComparer.OrdinalIgnoreCase));
        resolver
            .GetRestrictedFieldsAsync("integrations", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["email"], StringComparer.OrdinalIgnoreCase));

        var result = await new GetWebhookAuditTimelineQueryHandler(
            repo,
            BuildIdEncryption(),
            BuildTenantCaller(TenantA),
            auditRepo,
            restrictedFieldsResolver: resolver
        ).Handle(new GetWebhookAuditTimelineQuery(subId.ToString("D")), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value[0];
        item.ActorName.Should().Be("User");
        item.ActorInitials.Should().Be("US");
        item.Details.Should().Be("MaxRetries, Description");
        item.Summary.Should().NotContain("TimeoutSeconds");
        item.Summary.Should().NotContain("private@example.invalid");
    }

    [Fact]
    public void UpdateWebhookSubscriptionCommandEnforcesFlsWriteRestrictionsSafely()
    {
        typeof(IHasRestrictableFields)
            .IsAssignableFrom(typeof(UpdateWebhookSubscriptionCommand))
            .Should()
            .BeTrue();

        var omittedCmd = new UpdateWebhookSubscriptionCommand(
            Id: "enc-id",
            Url: null,
            Description: null,
            Events: null,
            Scope: null,
            MaxRetries: null,
            MaxConsecutiveFailures: null
        );
        omittedCmd.RestrictableResource.Should().Be("webhooks");
        omittedCmd.RestrictableResources.Should().BeEquivalentTo(["webhooks", "integrations"]);

        var restricted = new HashSet<string>(
            ["url", "timeoutSeconds", "deadLetterEnabled", "tags"],
            StringComparer.OrdinalIgnoreCase
        );

        // Omitted nullable fields remain patch-safe.
        FieldRestrictionWriteValidator
            .HasRestrictedWriteViolation(omittedCmd, restricted)
            .Should()
            .BeFalse();

        // Explicit unrestricted edit passes.
        var allowedEdit = omittedCmd with { Description = "Updated desc", MaxRetries = 5 };
        FieldRestrictionWriteValidator
            .HasRestrictedWriteViolation(allowedEdit, restricted)
            .Should()
            .BeFalse();

        // Explicit restricted writes (including false, 0, and empty array) fail closed.
        FieldRestrictionWriteValidator
            .HasRestrictedWriteViolation(
                omittedCmd with { Url = "https://evil.example.invalid" },
                restricted
            )
            .Should()
            .BeTrue();
        FieldRestrictionWriteValidator
            .HasRestrictedWriteViolation(omittedCmd with { TimeoutSeconds = 0 }, restricted)
            .Should()
            .BeTrue();
        FieldRestrictionWriteValidator
            .HasRestrictedWriteViolation(omittedCmd with { DeadLetterEnabled = false }, restricted)
            .Should()
            .BeTrue();
        FieldRestrictionWriteValidator
            .HasRestrictedWriteViolation(omittedCmd with { Tags = [] }, restricted)
            .Should()
            .BeTrue();
    }

    [Fact]
    public async Task FieldRestrictionEnforcementBehaviorBlocksWebhookAndIntegrationsRestrictedWrites()
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        resolver
            .GetRestrictedFieldsAsync("webhooks", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["timeoutSeconds"], StringComparer.OrdinalIgnoreCase));
        resolver
            .GetRestrictedFieldsAsync("integrations", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["url"], StringComparer.OrdinalIgnoreCase));

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("Field restricted");

        var behavior = new FieldRestrictionEnforcementBehavior<
            UpdateWebhookSubscriptionCommand,
            Result
        >(resolver, localizer);

        var baseCmd = new UpdateWebhookSubscriptionCommand(
            Id: "enc-id",
            Url: null,
            Description: null,
            Events: null,
            Scope: null,
            MaxRetries: null,
            MaxConsecutiveFailures: null
        );

        var nextCalled = false;
        var webhooksBlocked = await behavior.Handle(
            baseCmd with { TimeoutSeconds = 15 },
            () =>
            {
                nextCalled = true;
                return Task.FromResult(Result.Success());
            },
            CancellationToken.None
        );
        webhooksBlocked.IsSuccess.Should().BeFalse();
        webhooksBlocked.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        nextCalled.Should().BeFalse();

        var integrationsBlocked = await behavior.Handle(
            baseCmd with { Url = "https://other.example.invalid" },
            () =>
            {
                nextCalled = true;
                return Task.FromResult(Result.Success());
            },
            CancellationToken.None
        );
        integrationsBlocked.IsSuccess.Should().BeFalse();
        integrationsBlocked.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        nextCalled.Should().BeFalse();

        var allowed = await behavior.Handle(
            baseCmd with { Description = "Safe edit", MaxRetries = 4 },
            () =>
            {
                nextCalled = true;
                return Task.FromResult(Result.Success());
            },
            CancellationToken.None
        );
        allowed.IsSuccess.Should().BeTrue();
        nextCalled.Should().BeTrue();
    }

    private sealed class TestIntegrationsDbContext(
        DbContextOptions<TestIntegrationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    ) : IntegrationsDbContext(options, databaseOptions, currentUser);
}
