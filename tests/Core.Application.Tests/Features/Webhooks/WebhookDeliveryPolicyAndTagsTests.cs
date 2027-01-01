using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Features.Webhooks.Validators;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Security;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;

namespace Core.Application.Tests.Features.Webhooks;

/// <summary>
/// Unit tests verifying retry backoff strategies, tag allowlist normalization,
/// delivery/alerting bounds, fail-closed SubscribeAllEvents catalog materialization,
/// pre-mutation Update validation, and RetryPolicyUpdated auditing.
/// </summary>
public sealed class WebhookDeliveryPolicyAndTagsTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid ActorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Theory]
    [InlineData("Exponential", true, WebhookRetryBackoffStrategy.Exponential)]
    [InlineData("linear", true, WebhookRetryBackoffStrategy.Linear)]
    [InlineData(" FIXED ", true, WebhookRetryBackoffStrategy.Fixed)]
    [InlineData("0", false, WebhookRetryBackoffStrategy.Exponential)]
    [InlineData("1", false, WebhookRetryBackoffStrategy.Exponential)]
    [InlineData("99", false, WebhookRetryBackoffStrategy.Exponential)]
    [InlineData("", false, WebhookRetryBackoffStrategy.Exponential)]
    [InlineData("polynomial", false, WebhookRetryBackoffStrategy.Exponential)]
    public void RetryBackoffStrategy_TryParseStrict_RejectsNumericAndUnknownValues(
        string raw,
        bool expectedOk,
        WebhookRetryBackoffStrategy expectedStrategy
    )
    {
        var ok = WebhookRetryBackoffStrategyExtensions.TryParseStrict(raw, out var actual);
        ok.Should().Be(expectedOk);
        if (expectedOk)
            actual.Should().Be(expectedStrategy);
    }

    [Fact]
    public void ComputeNextRetryDelay_HonorsAllStrategiesMaxCapAnd429RetryAfter()
    {
        var exp = new WebhookSubscription
        {
            RetryBackoffStrategy = WebhookRetryBackoffStrategy.Exponential,
            InitialRetryDelaySeconds = 10,
            MaxRetryDelaySeconds = 35,
        };
        WebhookRetryPolicy.ComputeNextRetryDelay(exp, 1, 500).Should().Be(TimeSpan.FromSeconds(10));
        WebhookRetryPolicy.ComputeNextRetryDelay(exp, 2, 500).Should().Be(TimeSpan.FromSeconds(20));
        WebhookRetryPolicy.ComputeNextRetryDelay(exp, 3, 500).Should().Be(TimeSpan.FromSeconds(35));

        var linear = new WebhookSubscription
        {
            RetryBackoffStrategy = WebhookRetryBackoffStrategy.Linear,
            InitialRetryDelaySeconds = 15,
            MaxRetryDelaySeconds = 60,
        };
        WebhookRetryPolicy.ComputeNextRetryDelay(linear, 1, 500).Should().Be(TimeSpan.FromSeconds(15));
        WebhookRetryPolicy.ComputeNextRetryDelay(linear, 3, 500).Should().Be(TimeSpan.FromSeconds(45));
        WebhookRetryPolicy.ComputeNextRetryDelay(linear, 5, 500).Should().Be(TimeSpan.FromSeconds(60));

        var fixedPolicy = new WebhookSubscription
        {
            RetryBackoffStrategy = WebhookRetryBackoffStrategy.Fixed,
            InitialRetryDelaySeconds = 25,
            MaxRetryDelaySeconds = 120,
        };
        WebhookRetryPolicy.ComputeNextRetryDelay(fixedPolicy, 4, 500).Should().Be(TimeSpan.FromSeconds(25));

        // 429 Retry-After overrides strategy delay while staying capped at global MaxRetryDelay.
        WebhookRetryPolicy
            .ComputeNextRetryDelay(fixedPolicy, 1, 429, TimeSpan.FromSeconds(45))
            .Should()
            .Be(TimeSpan.FromSeconds(45));
        WebhookRetryPolicy
            .ComputeNextRetryDelay(fixedPolicy, 1, 429, TimeSpan.FromHours(10))
            .Should()
            .Be(WebhookRetryPolicy.MaxRetryDelay);
    }

    [Fact]
    public void TagsAllowlist_NormalizesDedupesAndRejectsInvalidEntries()
    {
        WebhookMetadataAllowlist
            .TryNormalizeTags(["  Prod ", "PROD", "billing.v2", "ops_1-a"], out var clean, out _)
            .Should()
            .BeTrue();
        clean.Should().BeEquivalentTo(["prod", "billing.v2", "ops_1-a"]);

        WebhookMetadataAllowlist.TryNormalizeTags([], out var empty, out _).Should().BeTrue();
        empty.Should().BeEmpty();

        WebhookMetadataAllowlist.TryNormalizeTags(["-bad"], out _, out _).Should().BeFalse();
        WebhookMetadataAllowlist.TryNormalizeTags(["bad!tag"], out _, out _).Should().BeFalse();
        WebhookMetadataAllowlist
            .TryNormalizeTags([new string('a', 33)], out _, out _)
            .Should()
            .BeFalse();
        WebhookMetadataAllowlist
            .TryNormalizeTags(
                Enumerable.Range(0, 11).Select(i => $"t{i}").ToArray(),
                out _,
                out _
            )
            .Should()
            .BeFalse();
    }

    [Fact]
    public void CreateValidator_EnforcesAllDeliveryBoundsAndAllowsEmptyEventsWhenSubscribeAll()
    {
        var validator = new CreateWebhookSubscriptionCommandValidator();
        var bad = validator.Validate(
            new CreateWebhookSubscriptionCommand(
                Url: "https://hooks.example.com/events",
                Description: null,
                Events: ["user.created"],
                TimeoutSeconds: 61,
                RetryBackoffStrategy: "0",
                InitialRetryDelaySeconds: 50,
                MaxRetryDelaySeconds: 40,
                Tags: ["bad!"],
                AlertFailureRatePercent: 101,
                AlertWindowMinutes: 4
            )
        );
        bad.IsValid.Should().BeFalse();
        bad.Errors.Select(e => e.PropertyName)
            .Should()
            .Contain(
                [
                    "TimeoutSeconds",
                    "RetryBackoffStrategy",
                    "MaxRetryDelaySeconds",
                    "Tags",
                    "AlertFailureRatePercent",
                    "AlertWindowMinutes",
                ]
            );

        var okAll = validator.Validate(
            new CreateWebhookSubscriptionCommand(
                Url: "https://hooks.example.com/events",
                Description: null,
                Events: [],
                SubscribeAllEvents: true
            )
        );
        okAll.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task CreateHandler_SubscribeAllEvents_FailsClosedAndExcludesPlatformEventsForTenants()
    {
        var repo = Substitute.For<IWebhookRepository>();
        WebhookSubscription? saved = null;
        repo.AddAsync(Arg.Do<WebhookSubscription>(s => saved = s), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var uow = Substitute.For<IWebhookUnitOfWork>();
        var features = Substitute.For<IFeatureChecker>();
        features.GetLimitAsync(TenantA, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(10);
        var protector = new AesGcmWebhookSecretProtector();
        var idEnc = CreateStubIdEncryption();
        var tenantCaller = FakeCurrentUser.Authenticated().ForTenant(TenantA).WithId(ActorId);

        // Missing catalog fails closed.
        var noCatalogHandler = new CreateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            tenantCaller,
            idEnc,
            features,
            protector,
            NullLogger<CreateWebhookSubscriptionCommandHandler>.Instance,
            eventRegistry: null
        );
        var noCatalogResult = await noCatalogHandler.Handle(
            new CreateWebhookSubscriptionCommand(
                Url: "https://hooks.example.com/events",
                Description: null,
                Events: [],
                SubscribeAllEvents: true
            ),
            CancellationToken.None
        );
        noCatalogResult.IsSuccess.Should().BeFalse();
        noCatalogResult.Error.Code.Should().Be("Webhook.EventCatalogUnavailable");

        var registry = Substitute.For<IWebhookEventRegistry>();
        registry
            .GetAll()
            .Returns(
                [
                    new WebhookEventTypeItem("user.created", "User", "User created"),
                    new WebhookEventTypeItem("tenant_domain.added", "Tenant Domain", "Domain"),
                    new WebhookEventTypeItem("tenant.created", "Tenant", "Platform tenant"),
                    new WebhookEventTypeItem("edition.updated", "Editions", "Platform edition"),
                    new WebhookEventTypeItem("commission.recorded", "Billing", "Platform comm"),
                    new WebhookEventTypeItem("audit.action", "Audit", "Platform audit"),
                    new WebhookEventTypeItem("*", "All", "Wildcard"),
                ]
            );

        var handler = new CreateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            tenantCaller,
            idEnc,
            features,
            protector,
            NullLogger<CreateWebhookSubscriptionCommandHandler>.Instance,
            registry
        );
        var result = await handler.Handle(
            new CreateWebhookSubscriptionCommand(
                Url: "https://hooks.example.com/events",
                Description: null,
                Events: ["*"],
                SubscribeAllEvents: true,
                Tags: ["  Prod ", "prod", "ops.main"],
                TimeoutSeconds: 15,
                RetryBackoffStrategy: "Linear",
                InitialRetryDelaySeconds: 20,
                MaxRetryDelaySeconds: 120,
                DeadLetterEnabled: false,
                AlertingEnabled: true,
                AlertFailureRatePercent: 10,
                AlertWindowMinutes: 30
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!.Events.Should().BeEquivalentTo(["tenant_domain.added", "user.created"]);
        saved.Tags.Should().BeEquivalentTo(["prod", "ops.main"]);
        saved.TimeoutSeconds.Should().Be(15);
        saved.RetryBackoffStrategy.Should().Be(WebhookRetryBackoffStrategy.Linear);
        saved.DeadLetterEnabled.Should().BeFalse();
        saved.AlertingEnabled.Should().BeTrue();
        saved.AlertFailureRatePercent.Should().Be(10);
        saved.AlertWindowMinutes.Should().Be(30);
    }

    [Fact]
    public async Task UpdateHandler_EmitsRetryPolicyAudit_ClearsTagsOnEmpty_AndLeavesEntityUntouchedOnFailure()
    {
        var subId = Guid.NewGuid();
        var sub = new WebhookSubscription
        {
            Id = subId,
            TenantId = TenantA,
            Scope = WebhookScope.TenantOnly,
            Url = "https://hooks.example.com/events",
            Events = ["user.created"],
            Tags = ["legacy"],
            TimeoutSeconds = 30,
            InitialRetryDelaySeconds = 10,
            MaxRetryDelaySeconds = 1800,
            RetryBackoffStrategy = WebhookRetryBackoffStrategy.Exponential,
            DeadLetterEnabled = true,
        };
        var repo = Substitute.For<IWebhookRepository>();
        repo.GetByIdAsync(subId, Arg.Any<CancellationToken>()).Returns(sub);
        var uow = Substitute.For<IWebhookUnitOfWork>();
        var audit = Substitute.For<IAuditService>();
        var idEnc = CreateStubIdEncryption();
        var handler = new UpdateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            idEnc,
            FakeCurrentUser.Authenticated().ForTenant(TenantA).WithId(ActorId),
            Substitute.For<ILocalizer>(),
            auditService: audit
        );

        // Invalid MaxRetryDelaySeconds (< existing InitialRetryDelaySeconds=10) must not mutate Name/Url/Tags.
        var bad = await handler.Handle(
            new UpdateWebhookSubscriptionCommand(
                idEnc.Encrypt(subId),
                Url: "https://hooks.example.com/changed",
                Description: null,
                Events: null,
                Scope: null,
                MaxRetries: null,
                MaxConsecutiveFailures: null,
                Name: "ShouldNotStick",
                MaxRetryDelaySeconds: 5
            ),
            CancellationToken.None
        );
        bad.IsSuccess.Should().BeFalse();
        bad.Error.Code.Should().Be("Webhook.InvalidRetryPolicy");
        sub.Url.Should().Be("https://hooks.example.com/events");
        sub.Name.Should().BeNull();
        sub.Tags.Should().BeEquivalentTo(["legacy"]);

        // Valid update changes retry policy and clears tags via empty array.
        var ok = await handler.Handle(
            new UpdateWebhookSubscriptionCommand(
                idEnc.Encrypt(subId),
                Url: null,
                Description: null,
                Events: null,
                Scope: null,
                MaxRetries: null,
                MaxConsecutiveFailures: null,
                TimeoutSeconds: 15,
                RetryBackoffStrategy: "Fixed",
                DeadLetterEnabled: false,
                Tags: []
            ),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        sub.TimeoutSeconds.Should().Be(15);
        sub.RetryBackoffStrategy.Should().Be(WebhookRetryBackoffStrategy.Fixed);
        sub.DeadLetterEnabled.Should().BeFalse();
        sub.Tags.Should().BeEmpty();
        await audit
            .Received(1)
            .LogEntityChangeAsync(
                eventType: "Webhook.RetryPolicyUpdated",
                entityType: nameof(WebhookSubscription),
                entityId: subId.ToString("D"),
                oldValues: Arg.Any<string?>(),
                newValues: Arg.Any<string?>(),
                changedProperties: Arg.Is<string>(p =>
                    p.Contains("TimeoutSeconds")
                    && p.Contains("RetryBackoffStrategy")
                    && p.Contains("DeadLetterEnabled")
                ),
                ct: Arg.Any<CancellationToken>()
            );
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
}
