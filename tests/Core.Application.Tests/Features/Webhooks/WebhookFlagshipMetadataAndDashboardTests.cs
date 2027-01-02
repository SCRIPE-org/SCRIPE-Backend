using System.Net;
using System.Text.Json;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Features.Webhooks.Queries;
using Core.Application.Features.Webhooks.Validators;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Security;
using Core.Infrastructure.Services;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MsOptions = Microsoft.Extensions.Options.Options;
using NSubstitute;
using TestCommon.Authorization;

namespace Core.Application.Tests.Features.Webhooks;

/// <summary>
/// Unit and SQLite integration tests covering flagship webhook metadata allowlists,
/// immutable environment enforcement across dispatch/test/retry, steward-only owner validation
/// and transfer auditing, zero-secret dashboard summaries, and non-PII owner options.
/// </summary>
public sealed class WebhookFlagshipMetadataAndDashboardTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid ActorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OwnerId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Theory]
    [InlineData("Production", true, WebhookEnvironment.Production)]
    [InlineData("staging", true, WebhookEnvironment.Staging)]
    [InlineData(" DEVELOPMENT ", true, WebhookEnvironment.Development)]
    [InlineData("0", false, WebhookEnvironment.Production)]
    [InlineData("1", false, WebhookEnvironment.Production)]
    [InlineData("99", false, WebhookEnvironment.Production)]
    [InlineData("", false, WebhookEnvironment.Production)]
    [InlineData("sandbox", false, WebhookEnvironment.Production)]
    public void WebhookEnvironment_TryParseStrict_RejectsNumericAndUnknownValues(
        string raw,
        bool expectedOk,
        WebhookEnvironment expectedEnv
    )
    {
        var ok = WebhookEnvironmentExtensions.TryParseStrict(raw, out var actual);
        ok.Should().Be(expectedOk);
        if (expectedOk)
            actual.Should().Be(expectedEnv);
    }

    [Fact]
    public void MetadataAllowlist_AndValidators_RejectInjectionAndUnknownTokens()
    {
        WebhookMetadataAllowlist.IsValidUseCase("automation").Should().BeTrue();
        WebhookMetadataAllowlist.IsValidUseCase("arbitrary_case").Should().BeFalse();
        WebhookMetadataAllowlist.IsValidIconKey("webhook").Should().BeTrue();
        WebhookMetadataAllowlist.IsValidIconKey("<svg onload=alert(1)>").Should().BeFalse();
        WebhookMetadataAllowlist.IsValidIconColor("lime").Should().BeTrue();
        WebhookMetadataAllowlist.IsValidIconColor("#a3e635").Should().BeFalse();

        var validator = new CreateWebhookSubscriptionCommandValidator();
        var bad = validator.Validate(
            new CreateWebhookSubscriptionCommand(
                Url: "https://hooks.example.com/events",
                Description: "desc",
                Events: ["user.created"],
                Scope: "tenant_only",
                Name: new string('n', 101),
                Environment: "0",
                UseCase: "bad",
                IconKey: "https://evil.test/icon.svg",
                IconColor: "red;background:url(x)"
            )
        );
        bad.IsValid.Should().BeFalse();
        bad.Errors.Select(e => e.PropertyName)
            .Should()
            .Contain(["Name", "Environment", "UseCase", "IconKey", "IconColor"]);

        var blankEnv = validator.Validate(
            new CreateWebhookSubscriptionCommand(
                Url: "https://hooks.example.com/events",
                Description: "desc",
                Events: ["user.created"],
                Scope: "tenant_only",
                Environment: ""
            )
        );
        blankEnv.IsValid.Should().BeFalse();
        blankEnv.Errors.Select(e => e.PropertyName).Should().Contain("Environment");
    }

    [Fact]
    public async Task CreateWebhook_PersistsFlagshipMetadataAndRejectsInvalidOrForeignOwner()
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
        var userReader = Substitute.For<IUserReader>();
        userReader
            .GetByIdAsync(TenantA, OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new UserSummary(OwnerId, TenantA, "mona.ali", "mona@club.test")));
        userReader
            .GetByIdAsync(TenantA, TenantB, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<UserSummary>(Error.NotFound("User.NotFound", "Not found")));

        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA).WithId(ActorId);
        var handler = new CreateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            caller,
            idEnc,
            features,
            protector,
            NullLogger<CreateWebhookSubscriptionCommandHandler>.Instance,
            eventRegistry: null,
            userReader
        );

        var foreignOwner = await handler.Handle(
            new CreateWebhookSubscriptionCommand(
                Url: "https://hooks.example.com/events",
                Description: null,
                Events: ["user.created"],
                OwnerUserId: idEnc.Encrypt(TenantB)
            ),
            CancellationToken.None
        );
        foreignOwner.IsSuccess.Should().BeFalse();
        foreignOwner.Error.Code.Should().Be("Webhook.InvalidOwner");
        await repo.DidNotReceive().AddAsync(Arg.Any<WebhookSubscription>(), Arg.Any<CancellationToken>());

        var invalidEnv = await handler.Handle(
            new CreateWebhookSubscriptionCommand(
                Url: "https://hooks.example.com/events",
                Description: null,
                Events: ["user.created"],
                Environment: "0"
            ),
            CancellationToken.None
        );
        invalidEnv.IsSuccess.Should().BeFalse();
        invalidEnv.Error.Code.Should().Be("Webhook.InvalidEnvironment");

        var ok = await handler.Handle(
            new CreateWebhookSubscriptionCommand(
                Url: "https://hooks.example.com/events",
                Description: "CRM sync",
                Events: ["user.created"],
                Name: "CRM Events",
                Environment: "Staging",
                UseCase: "connector",
                IconKey: "plug",
                IconColor: "sky",
                OwnerUserId: idEnc.Encrypt(OwnerId)
            ),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!.Environment.Should().Be(WebhookEnvironment.Staging);
        saved.Name.Should().Be("CRM Events");
        saved.UseCase.Should().Be("connector");
        saved.IconKey.Should().Be("plug");
        saved.IconColor.Should().Be("sky");
        saved.OwnerUserId.Should().Be(OwnerId);
        ok.Value.Environment.Should().Be("Staging");
        ok.Value.OwnerName.Should().Be("mona.ali");
        ok.Value.OwnerEmail.Should().Be("mona@club.test");
        ok.Value.OwnerInitials.Should().Be("MA");
        ok.Value.OwnerUserId.Should().Be(idEnc.Encrypt(OwnerId));

        // Platform admin drilled into TenantA omitting OwnerUserId must not self-assign as tenant steward.
        var drilledAdmin = Substitute.For<ICurrentUser>();
        drilledAdmin.Id.Returns(ActorId);
        drilledAdmin.IsSystemProtectedUser.Returns(true);
        drilledAdmin.ContextTenantId.Returns(TenantA);
        drilledAdmin.ClaimTenantId.Returns((Guid?)null);
        drilledAdmin.EffectiveTenantId.Returns(TenantA);
        drilledAdmin.TenantId.Returns(TenantA);
        drilledAdmin.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        saved = null;
        var adminHandler = new CreateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            drilledAdmin,
            idEnc,
            features,
            protector,
            NullLogger<CreateWebhookSubscriptionCommandHandler>.Instance,
            eventRegistry: null,
            userReader
        );
        var adminCreated = await adminHandler.Handle(
            new CreateWebhookSubscriptionCommand(
                Url: "https://hooks.example.com/admin",
                Description: "Admin created",
                Events: ["user.created"]
            ),
            CancellationToken.None
        );
        adminCreated.IsSuccess.Should().BeTrue();
        saved!.OwnerUserId.Should().BeNull();
    }

    [Fact]
    public async Task UpdateWebhook_AuditsOwnerTransfer_IsImmutableOnEnvironment_AndValidatesBeforeMutating()
    {
        var sub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Scope = WebhookScope.TenantOnly,
            Environment = WebhookEnvironment.Production,
            Url = "https://hooks.example.com/events",
            Events = ["user.created"],
            Name = "Original Name",
            OwnerUserId = ActorId,
            Secret = "enc:placeholder",
        };
        var repo = Substitute.For<IWebhookRepository>();
        repo.GetByIdAsync(sub.Id, Arg.Any<CancellationToken>()).Returns(sub);
        var uow = Substitute.For<IWebhookUnitOfWork>();
        var idEnc = CreateStubIdEncryption();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        var userReader = Substitute.For<IUserReader>();
        userReader
            .GetByIdAsync(TenantA, OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new UserSummary(OwnerId, TenantA, "karim.hassan", "karim@club.test")));
        userReader
            .GetByIdAsync(TenantA, TenantB, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<UserSummary>(Error.NotFound("User.NotFound", "Not found")));
        var audit = Substitute.For<IAuditService>();
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA).WithId(ActorId);

        var handler = new UpdateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            idEnc,
            caller,
            localizer,
            eventRegistry: null,
            userReader,
            audit
        );

        // Invalid owner must fail BEFORE mutating Name on the tracked entity.
        var bad = await handler.Handle(
            new UpdateWebhookSubscriptionCommand(
                idEnc.Encrypt(sub.Id),
                Url: null,
                Description: null,
                Events: null,
                Scope: null,
                MaxRetries: null,
                MaxConsecutiveFailures: null,
                Name: "Should Not Persist",
                OwnerUserId: idEnc.Encrypt(TenantB)
            ),
            CancellationToken.None
        );
        bad.IsSuccess.Should().BeFalse();
        bad.Error.Code.Should().Be("Webhook.InvalidOwner");
        sub.Name.Should().Be("Original Name");
        sub.OwnerUserId.Should().Be(ActorId);

        // Valid transfer emits encrypted audit IDs without changing immutable Environment.
        var ok = await handler.Handle(
            new UpdateWebhookSubscriptionCommand(
                idEnc.Encrypt(sub.Id),
                Url: null,
                Description: null,
                Events: null,
                Scope: null,
                MaxRetries: null,
                MaxConsecutiveFailures: null,
                Name: "Updated Name",
                UseCase: "automation",
                IconKey: "zap",
                IconColor: "lime",
                OwnerUserId: idEnc.Encrypt(OwnerId)
            ),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        sub.Name.Should().Be("Updated Name");
        sub.OwnerUserId.Should().Be(OwnerId);
        sub.Environment.Should().Be(WebhookEnvironment.Production);
        await audit
            .Received(1)
            .LogEntityChangeAsync(
                "Webhook.OwnerTransferred",
                nameof(WebhookSubscription),
                sub.Id.ToString("D"),
                idEnc.Encrypt(ActorId),
                idEnc.Encrypt(OwnerId),
                nameof(WebhookSubscription.OwnerUserId),
                Arg.Any<CancellationToken>()
            );

        // Update request DTO intentionally exposes no Environment property.
        typeof(UpdateWebhookRequest).GetProperty("Environment").Should().BeNull();
        typeof(UpdateWebhookSubscriptionCommand).GetProperty("Environment").Should().BeNull();

        // null = omit/no-op, "" (or whitespace) = clear to DB null.
        var omit = await handler.Handle(
            new UpdateWebhookSubscriptionCommand(
                idEnc.Encrypt(sub.Id),
                Url: null,
                Description: null,
                Events: null,
                Scope: null,
                MaxRetries: null,
                MaxConsecutiveFailures: null
            ),
            CancellationToken.None
        );
        omit.IsSuccess.Should().BeTrue();
        sub.Name.Should().Be("Updated Name");
        sub.UseCase.Should().Be("automation");
        sub.IconKey.Should().Be("zap");
        sub.IconColor.Should().Be("lime");
        sub.OwnerUserId.Should().Be(OwnerId);

        var clear = await handler.Handle(
            new UpdateWebhookSubscriptionCommand(
                idEnc.Encrypt(sub.Id),
                Url: null,
                Description: null,
                Events: null,
                Scope: null,
                MaxRetries: null,
                MaxConsecutiveFailures: null,
                Name: "",
                UseCase: "",
                IconKey: "   ",
                IconColor: "",
                OwnerUserId: ""
            ),
            CancellationToken.None
        );
        clear.IsSuccess.Should().BeTrue();
        sub.Name.Should().BeNull();
        sub.UseCase.Should().BeNull();
        sub.IconKey.Should().BeNull();
        sub.IconColor.Should().BeNull();
        sub.OwnerUserId.Should().BeNull();
        await audit
            .Received(1)
            .LogEntityChangeAsync(
                "Webhook.OwnerTransferred",
                nameof(WebhookSubscription),
                sub.Id.ToString("D"),
                idEnc.Encrypt(OwnerId),
                null,
                nameof(WebhookSubscription.OwnerUserId),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetWebhookById_AndList_MaskSecret_SuppressFlsOwnerEmail_AndFilterEnvironment()
    {
        var sub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Scope = WebhookScope.TenantOnly,
            Environment = WebhookEnvironment.Staging,
            Url = "https://hooks.example.com/events",
            Name = "Staging Sync",
            Events = ["user.created"],
            OwnerUserId = OwnerId,
            Secret = "enc:secret-ciphertext-must-never-leak",
        };
        var repo = Substitute.For<IWebhookRepository>();
        repo.GetByIdAsync(sub.Id, Arg.Any<CancellationToken>()).Returns(sub);
        repo.GetPagedAsync(1, 20, null, null, TenantA, Arg.Any<CancellationToken>(), WebhookEnvironment.Staging)
            .Returns(([sub], 1));

        var idEnc = CreateStubIdEncryption();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        var userReader = Substitute.For<IUserReader>();
        userReader
            .GetByIdAsync(TenantA, OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new UserSummary(OwnerId, TenantA, "mona.ali", "private@club.test")));

        var flsCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithRestrictedFields("webhooks", "ownerEmail");

        var detailHandler = new GetWebhookSubscriptionByIdQueryHandler(
            repo,
            idEnc,
            flsCaller,
            localizer,
            userReader
        );
        var detail = await detailHandler.Handle(
            new GetWebhookSubscriptionByIdQuery(idEnc.Encrypt(sub.Id)),
            CancellationToken.None
        );
        detail.IsSuccess.Should().BeTrue();
        detail.Value.Secret.Should().Be(WebhookSecretMask.RedactedSentinel);
        detail.Value.OwnerName.Should().Be("mona.ali");
        detail.Value.OwnerEmail.Should().BeNull();
        detail.Value.Environment.Should().Be("Staging");

        var listHandler = new GetWebhookSubscriptionsQueryHandler(repo, idEnc, flsCaller, userReader);
        var list = await listHandler.Handle(
            new GetWebhookSubscriptionsQuery(1, 20, Environment: "Staging"),
            CancellationToken.None
        );
        list.IsSuccess.Should().BeTrue();
        list.Value.Items.Should().ContainSingle();
        list.Value.Items[0].Name.Should().Be("Staging Sync");
        list.Value.Items[0].OwnerName.Should().Be("mona.ali");
        list.Value.Items[0].OwnerInitials.Should().Be("MA");

        var badList = await listHandler.Handle(
            new GetWebhookSubscriptionsQuery(1, 20, Environment: "0"),
            CancellationToken.None
        );
        badList.IsSuccess.Should().BeFalse();
        badList.Error.Code.Should().Be("Webhook.InvalidEnvironment");

        // Blank username must never fall back to FLS-restricted email.
        userReader
            .GetByIdAsync(TenantA, OwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new UserSummary(OwnerId, TenantA, "", "private@club.test")));
        var blankDetail = await detailHandler.Handle(
            new GetWebhookSubscriptionByIdQuery(idEnc.Encrypt(sub.Id)),
            CancellationToken.None
        );
        blankDetail.IsSuccess.Should().BeTrue();
        blankDetail.Value.OwnerName.Should().BeNullOrEmpty();
        blankDetail.Value.OwnerEmail.Should().BeNull();
        JsonSerializer.Serialize(blankDetail.Value).Should().NotContain("private@club.test");
    }

    [Fact]
    public void HostEnvironmentResolver_EnforcesProductionOverrideLockAndFailClosedUnknownHosts()
    {
        typeof(WebhookRuntimeOptions).GetProperty("EnforceEnvironmentMatch").Should().BeNull();
        typeof(IWebhookHostEnvironmentResolver).GetProperty("ShouldEnforceMatch").Should().BeNull();

        var prodResolver = new WebhookHostEnvironmentResolver(
            MsOptions.Create(new WebhookRuntimeOptions { HostEnvironment = "Development" }),
            new FakeHostEnvironment(Environments.Production)
        );
        prodResolver.CurrentEnvironment.Should().Be(WebhookEnvironment.Production);
        prodResolver.IsConfigurationValid.Should().BeTrue();

        var invalidResolver = new WebhookHostEnvironmentResolver(
            MsOptions.Create(new WebhookRuntimeOptions { HostEnvironment = "0" }),
            new FakeHostEnvironment(Environments.Staging)
        );
        invalidResolver.IsConfigurationValid.Should().BeFalse();

        var unconfiguredUat = new WebhookHostEnvironmentResolver(
            MsOptions.Create(new WebhookRuntimeOptions()),
            new FakeHostEnvironment("UAT")
        );
        unconfiguredUat.IsConfigurationValid.Should().BeFalse();

        var devResolver = new WebhookHostEnvironmentResolver(
            MsOptions.Create(new WebhookRuntimeOptions()),
            new FakeHostEnvironment(Environments.Development)
        );
        devResolver.CurrentEnvironment.Should().Be(WebhookEnvironment.Development);
        devResolver.IsConfigurationValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(WebhookEnvironment.Production, WebhookEnvironment.Production, true)]
    [InlineData(WebhookEnvironment.Production, WebhookEnvironment.Staging, false)]
    [InlineData(WebhookEnvironment.Production, WebhookEnvironment.Development, false)]
    [InlineData(WebhookEnvironment.Staging, WebhookEnvironment.Production, false)]
    [InlineData(WebhookEnvironment.Staging, WebhookEnvironment.Staging, true)]
    [InlineData(WebhookEnvironment.Staging, WebhookEnvironment.Development, false)]
    [InlineData(WebhookEnvironment.Development, WebhookEnvironment.Production, false)]
    [InlineData(WebhookEnvironment.Development, WebhookEnvironment.Staging, false)]
    [InlineData(WebhookEnvironment.Development, WebhookEnvironment.Development, true)]
    public async Task WebhookService_Enforces3x3EnvironmentMatrix_IgnoringUrlAndName(
        WebhookEnvironment hostEnv,
        WebhookEnvironment subEnv,
        bool shouldDeliver
    )
    {
        var sub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Scope = WebhookScope.TenantOnly,
            Environment = subEnv,
            // Name and URL intentionally contradict persisted Environment to prove neither is trusted.
            Name = "staging development production hook",
            Url = "https://staging.example.com/dev/prod",
            Events = ["user.created"],
            Secret = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
            IsActive = true,
        };

        var repo = Substitute.For<IWebhookRepository>();
        repo.GetActiveByEventAsync("user.created", Arg.Any<CancellationToken>()).Returns([sub]);
        repo.GetByIdAsync(sub.Id, Arg.Any<CancellationToken>()).Returns(sub);
        var uow = Substitute.For<IWebhookUnitOfWork>();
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
                    SubscriptionId = sub.Id,
                    TenantId = sub.TenantId,
                    HttpStatusCode = 200,
                    IsSuccess = true,
                    LatencyMs = 12,
                }
            );

        var envResolver = new WebhookHostEnvironmentResolver(
            MsOptions.Create(new WebhookRuntimeOptions { HostEnvironment = hostEnv.ToString() }),
            new FakeHostEnvironment(Environments.Development)
        );
        var services = new ServiceCollection();
        services.AddScoped(_ => repo);
        services.AddScoped(_ => uow);
        services.AddSingleton<IWebhookHostEnvironmentResolver>(envResolver);
        using var provider = services.BuildServiceProvider();

        var service = new WebhookService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            engine,
            new FakeHostEnvironment(Environments.Development),
            NullLogger<WebhookService>.Instance,
            hostEnvironmentResolver: envResolver
        );

        await service.DispatchAsync("user.created", new { ok = true }, TenantA, CancellationToken.None);
        var testResult = await service.TestAsync(sub.Id, CancellationToken.None);

        var expectedCalls = shouldDeliver ? 2 : 0;
        await engine
            .Received(expectedCalls)
            .DeliverAsync(
                Arg.Any<WebhookSubscription>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
        testResult.IsSuccess.Should().Be(shouldDeliver);
    }

    [Fact]
    public async Task WebhookRetryJob_SkipsDeliveryWithoutDeadLetterOnEnvironmentMismatch()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var sub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Scope = WebhookScope.TenantOnly,
            Environment = WebhookEnvironment.Staging,
            Url = "https://hooks.example.com/events",
            Events = ["user.created"],
            Secret = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
            IsActive = true,
        };
        var originalNextRetryAt = DateTime.UtcNow.AddSeconds(-10);
        // Truncate to whole milliseconds to match SQLite/Oracle round-trip precision cleanly.
        originalNextRetryAt = new DateTime(
            originalNextRetryAt.Ticks - (originalNextRetryAt.Ticks % TimeSpan.TicksPerMillisecond),
            DateTimeKind.Utc
        );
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
            NextRetryAt = originalNextRetryAt,
            AttemptNumber = 1,
            MaxAttempts = 4,
            CreatedAt = DateTime.UtcNow.AddMinutes(-1),
        };
        await harness.SeedAsync(sub, log);

        var engine = Substitute.For<IWebhookDeliveryEngine>();
        var prodEnv = new WebhookHostEnvironmentResolver(
            MsOptions.Create(new WebhookRuntimeOptions()),
            new FakeHostEnvironment(Environments.Production)
        );
        using var provider = harness.BuildJobProvider(engine, prodEnv);
        var job = new WebhookRetryJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<WebhookRetryJob>.Instance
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

        await using var verify = harness.CreateDb(null);
        var persisted = await verify
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(l => l.Id == log.Id);
        persisted.Status.Should().Be(DeliveryStatus.Retrying);
        // Lease starvation guard: mismatched host MUST NOT stamp a claim lease onto NextRetryAt.
        persisted.NextRetryAt.Should().Be(originalNextRetryAt);
    }

    [Fact]
    public async Task DashboardSummary_ProjectsHostOnly_ZeroSecrets_GapFilledTrend_AndDualFeatureGate()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        const string urlToken = "super-secret-query-token";
        const string payloadCanary = "SENSITIVE_PAYLOAD_CANARY";
        const string headerCanary = "SENSITIVE_HEADER_CANARY";
        const string bodyCanary = "SENSITIVE_RESPONSE_CANARY";

        var activeSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Scope = WebhookScope.TenantOnly,
            Environment = WebhookEnvironment.Production,
            Name = "Billing Sync",
            UseCase = "connector",
            IconKey = "plug",
            IconColor = "sky",
            Url = $"https://user:pass@billing.example.com:8443/ingest?token={urlToken}#frag",
            Events = ["invoice.paid"],
            Secret = "enc:SECRET_AT_REST_CANARY",
            PreviousSecret = "enc:PREV_SECRET_CANARY",
            IsActive = true,
        };
        var stagingSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Scope = WebhookScope.TenantOnly,
            Environment = WebhookEnvironment.Staging,
            Name = "Staging Hook",
            Url = "https://staging.example.com/hook",
            Events = ["invoice.paid"],
            Secret = "enc:SECRET_STAGING",
            IsActive = true,
        };
        var autoDisabledSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Scope = WebhookScope.TenantOnly,
            Environment = WebhookEnvironment.Production,
            Name = "Broken Hook",
            Url = "https://broken.example.com/hook",
            Events = ["invoice.paid"],
            Secret = "enc:SECRET_BROKEN",
            IsActive = false,
            ConsecutiveFailures = 10,
            MaxConsecutiveFailures = 10,
            LastDeliveryStatus = "Auto-disabled",
        };
        var foreignSub = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = TenantB,
            Scope = WebhookScope.TenantOnly,
            Environment = WebhookEnvironment.Production,
            Url = "https://tenantb.example.com/hook",
            Events = ["invoice.paid"],
            Secret = "enc:FOREIGN",
            IsActive = true,
        };

        var now = DateTime.UtcNow;
        await harness.SeedAsync(
            [activeSub, autoDisabledSub, stagingSub, foreignSub],
            [
                new WebhookDeliveryLog
                {
                    Id = Guid.NewGuid(),
                    SubscriptionId = activeSub.Id,
                    TenantId = TenantA,
                    EventDeliveryId = Guid.NewGuid(),
                    EventType = "invoice.paid",
                    PayloadJson = payloadCanary,
                    RequestUrl = activeSub.Url,
                    RequestHeaders = headerCanary,
                    ResponseBody = bodyCanary,
                    HttpStatusCode = 200,
                    IsSuccess = true,
                    Status = DeliveryStatus.Delivered,
                    LatencyMs = 100,
                    CreatedAt = now.AddMinutes(-30),
                },
                new WebhookDeliveryLog
                {
                    Id = Guid.NewGuid(),
                    SubscriptionId = autoDisabledSub.Id,
                    TenantId = TenantA,
                    EventDeliveryId = Guid.NewGuid(),
                    EventType = "invoice.paid",
                    PayloadJson = payloadCanary,
                    RequestUrl = autoDisabledSub.Url,
                    HttpStatusCode = 500,
                    IsSuccess = false,
                    Status = DeliveryStatus.DeadLettered,
                    LatencyMs = 200,
                    CreatedAt = now.AddMinutes(-10),
                },
                new WebhookDeliveryLog
                {
                    Id = Guid.NewGuid(),
                    SubscriptionId = foreignSub.Id,
                    TenantId = TenantB,
                    EventDeliveryId = Guid.NewGuid(),
                    EventType = "invoice.paid",
                    PayloadJson = "{}",
                    RequestUrl = foreignSub.Url,
                    HttpStatusCode = 200,
                    IsSuccess = true,
                    Status = DeliveryStatus.Delivered,
                    LatencyMs = 5,
                    CreatedAt = now.AddMinutes(-5),
                },
            ]
        );

        await using var db = harness.CreateDb(TenantA);
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var repo = new WebhookRepository(db, Substitute.For<ITenantHierarchyService>(), currentUser: caller);
        var idEnc = CreateStubIdEncryption();
        var features = Substitute.For<IFeatureChecker>();
        features.IsEnabledAsync(TenantA, "Integrations.Enabled", Arg.Any<CancellationToken>()).Returns(true);
        features.IsEnabledAsync(TenantA, "Integrations.Webhooks.Enabled", Arg.Any<CancellationToken>()).Returns(true);

        var query = new GetWebhookDashboardSummaryQuery(Days: 7, Environment: "Production");
        query.RequiredFeatureNames.Should().BeEquivalentTo(["Integrations.Enabled", "Integrations.Webhooks.Enabled"]);

        var handler = new GetWebhookDashboardSummaryQueryHandler(repo, idEnc, caller, features);
        var result = await handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var summary = result.Value;
        summary.Days.Should().Be(7);
        summary.TotalEndpoints.Should().Be(2);
        summary.ActiveEndpoints.Should().Be(1);
        summary.AutoDisabledEndpoints.Should().Be(1);
        summary.DisabledEndpoints.Should().Be(1);
        summary.TotalDeliveriesPeriod.Should().Be(2);
        summary.PreviousPeriodDeliveries.Should().Be(0);
        summary.DeltaPct.Should().BeNull();
        summary.DeliveredCount.Should().Be(1);
        summary.FailedCount.Should().Be(1);
        summary.DeadLetteredCount.Should().Be(1);
        summary.RetryingCount.Should().Be(0);
        summary.SuccessRatePct.Should().Be(50.0);
        summary.DailyTrend.Should().HaveCount(7);
        summary.TopEndpoints.Should().Contain(e =>
            e.UrlHost == "https://billing.example.com:8443"
            && e.DeliveredCount == 1
            && e.FailedCount == 0
        );
        summary.PerEndpointUsage.Should().Contain(u =>
            u.SubscriptionId == idEnc.Encrypt(autoDisabledSub.Id)
            && u.FailedCount == 1
            && u.ConsecutiveFailures == 10
            && u.IsAutoDisabled
        );
        summary.AutoDisabledIds.Should().ContainSingle().Which.Should().Be(idEnc.Encrypt(autoDisabledSub.Id));

        var camelJson = JsonSerializer.Serialize(
            summary,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }
        );
        using (var doc = JsonDocument.Parse(camelJson))
        {
            var root = doc.RootElement;
            root.TryGetProperty("disabledEndpoints", out _).Should().BeTrue();
            root.TryGetProperty("deliveredCount", out _).Should().BeTrue();
            root.TryGetProperty("failedCount", out _).Should().BeTrue();
            root.TryGetProperty("deadLetteredCount", out _).Should().BeTrue();
            root.TryGetProperty("retryingCount", out _).Should().BeTrue();
            root.TryGetProperty("autoDisabledIds", out _).Should().BeTrue();
        }
        camelJson.Should().NotContain(urlToken);
        camelJson.Should().NotContain("user:pass");
        camelJson.Should().NotContain(payloadCanary);
        camelJson.Should().NotContain(headerCanary);
        camelJson.Should().NotContain(bodyCanary);
        camelJson.Should().NotContain("SECRET_AT_REST_CANARY");
        camelJson.Should().NotContain("PREV_SECRET_CANARY");

        // Disabled parent Integrations.Enabled feature must deny even when sub-feature is true.
        features.IsEnabledAsync(TenantA, "Integrations.Enabled", Arg.Any<CancellationToken>()).Returns(false);
        var disabled = await handler.Handle(query, CancellationToken.None);
        disabled.IsSuccess.Should().BeFalse();
        disabled.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task OwnerOptions_AndController_EnforcePermissions_OmitEmail_AndRejectInvalidEnv()
    {
        var userReader = Substitute.For<IUserReader>();
        var list = Enumerable
            .Range(1, 105)
            .Select(i => new UserSummary(Guid.NewGuid(), TenantA, $"user{i:000}", $"user{i:000}@club.test"))
            .ToList();
        userReader
            .GetUsersWithPermissionAsync(TenantA, "webhooks.view", null, Arg.Any<CancellationToken>())
            .Returns(list);
        var features = Substitute.For<IFeatureChecker>();
        features.IsEnabledAsync(TenantA, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        var idEnc = CreateStubIdEncryption();

        var query = new GetWebhookOwnerOptionsQuery(TenantA, Search: null, Take: 200);
        query.RequiredFeatureNames.Should().BeEquivalentTo(["Integrations.Enabled", "Integrations.Webhooks.Enabled"]);

        var handler = new GetWebhookOwnerOptionsQueryHandler(idEnc, userReader, features);
        var result = await handler.Handle(query, CancellationToken.None);
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(100);
        JsonSerializer.Serialize(result.Value).Should().NotContain("@club.test");
        typeof(WebhookOwnerOptionDto).GetProperty("Email").Should().BeNull();

        var mediator = Substitute.For<ISender>();
        var viewOnly = FakeCurrentUser.Authenticated().ForTenant(TenantA).WithPermissions("webhooks.view");
        var viewController = new WebhookDashboardController(mediator, viewOnly);

        var forbidden = await viewController.GetOwnerOptions();
        forbidden.Should().BeOfTypeAndWhich<ObjectResult>()
            .Subject.StatusCode.Should().Be((int)HttpStatusCode.Forbidden);

        var badEnv = await viewController.GetDashboardSummary(30, "0");
        badEnv.Should().BeOfTypeAndWhich<ObjectResult>()
            .Subject.StatusCode.Should().Be((int)HttpStatusCode.UnprocessableEntity);

        var creator = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("webhooks.view", "webhooks.create");
        mediator.Send(Arg.Any<GetWebhookOwnerOptionsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<WebhookOwnerOptionDto>>([]));
        var okOwners = await new WebhookDashboardController(mediator, creator).GetOwnerOptions();
        okOwners.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task OwnerOptions_ReturnsEmptyListWhenUserReaderOmitted()
    {
        var handler = new GetWebhookOwnerOptionsQueryHandler(CreateStubIdEncryption());
        var result = await handler.Handle(
            new GetWebhookOwnerOptionsQuery(TenantA),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task ManagementQueriesMatchOnlyTheSelectedOwnerAndExcludeDeletedEndpoints()
    {
        await using var harness = await SqliteIntegrationsHarness.CreateAsync();
        var now = DateTime.UtcNow;

        static WebhookSubscription Subscription(Guid? owner, bool deleted = false) =>
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = owner,
                Scope = owner.HasValue ? WebhookScope.TenantOnly : WebhookScope.PlatformOnly,
                Environment = WebhookEnvironment.Production,
                Url = $"https://example.invalid/{Guid.NewGuid():N}",
                Events = ["invoice.paid"],
                Secret = "test-only",
                IsActive = true,
                IsDeleted = deleted,
            };

        var platform = Subscription(null);
        var subA = Subscription(TenantA);
        var subB = Subscription(TenantB);
        WebhookSubscription[] subs = [platform, subA, subB, Subscription(null, true), Subscription(TenantA, true)];
        var logs = subs.Select(sub => new WebhookDeliveryLog
        {
            Id = Guid.NewGuid(),
            SubscriptionId = sub.Id,
            TenantId = sub.TenantId,
            EventDeliveryId = Guid.NewGuid(),
            EventType = "invoice.paid",
            PayloadJson = "{}",
            RequestUrl = sub.Url,
            HttpStatusCode = 503,
            Status = DeliveryStatus.DeadLettered,
            CreatedAt = now.AddMinutes(-5),
        }).ToArray();
        await harness.SeedAsync(subs, logs);

        var ids = subs.Select(sub => sub.Id).ToArray();
        foreach (var owned in new[] { platform, subA, subB })
        {
            var tenant = owned.TenantId;
            await using var db = harness.CreateDb(tenant);
            var user = FakeCurrentUser.SystemProtectedUser()
                .WithPermissions(FakeCurrentUser.DrillDownPermission)
                .WithTenantContext(tenant);
            var repo = new WebhookRepository(db, Substitute.For<ITenantHierarchyService>(), currentUser: user);

            var (page, total) = await repo.GetPagedAsync(1, 20, null, null, tenant, default);
            Assert.Equal(1, total);
            Assert.Equal(owned.Id, Assert.Single(page).Id);
            Assert.Equal(owned.Id, Assert.Single(await repo.GetAllByTenantAsync(tenant, default)).Id);
            var metrics = await repo.GetDashboardLogMetricsAsync(tenant, now.AddHours(-1), now, ids);
            Assert.Equal(owned.Id, Assert.Single(metrics).SubscriptionId);
            var (recent, count) = await repo.GetRecentDeliveriesAsync(tenant, "failed", 20);
            Assert.Equal(1, count);
            Assert.Equal(owned.Id, Assert.Single(recent).SubscriptionId);
            var health = await repo.GetHealthSummaryAsync(tenant, default);
            Assert.Equal(1, health.ActiveEndpoints);
            Assert.Equal(1, health.Last24hTotal);
            Assert.Equal(1, health.TotalDeadLettered);
            Assert.Empty(db.ChangeTracker.Entries());

            var other = tenant.HasValue ? platform : subA;
            Assert.Empty(await repo.GetAllByTenantAsync(other.TenantId, default));
            Assert.Empty((await repo.GetRecentDeliveriesAsync(other.TenantId, "all", 20)).Items);
            Assert.Null(await repo.GetByIdAsync(other.Id, default));
            Assert.Equal(0, (await repo.GetAnalyticsSummaryAsync(other.Id, default)).TotalEvents);
            Assert.Equal(1, (await repo.GetAnalyticsSummaryAsync(owned.Id, default)).TotalEvents);
        }

        await using var platformDb = harness.CreateDb(tenantId: null);
        ICurrentUser?[] callers = [null, FakeCurrentUser.Authenticated(), FakeCurrentUser.Authenticated().ForTenant(TenantA)];
        foreach (var caller in callers)
        {
            var denied = new WebhookRepository(platformDb, Substitute.For<ITenantHierarchyService>(), currentUser: caller);
            Assert.Empty(await denied.GetAllByTenantAsync(null, default));
            Assert.Empty(await denied.GetDashboardLogMetricsAsync(null, now.AddHours(-1), now, ids));
            Assert.Empty((await denied.GetRecentDeliveriesAsync(null, "all", 20)).Items);
            Assert.Empty((await denied.GetPagedAsync(1, 20, null, null, null, default)).Items);
            Assert.Equal(0, (await denied.GetHealthSummaryAsync(null, default)).Last24hTotal);
        }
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

    private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Core.Application.Tests";
        public string ContentRootPath { get; set; } = Directory.GetCurrentDirectory();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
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

        public TestIntegrationsDbContext CreateDb(Guid? tenantId)
        {
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns(tenantId);
            var options = new DbContextOptionsBuilder<TestIntegrationsDbContext>()
                .UseSqlite(_connection)
                .Options;
            return new TestIntegrationsDbContext(options, new DatabaseOptions(), currentUser);
        }

        public Task SeedAsync(WebhookSubscription sub, params WebhookDeliveryLog[] logs) =>
            SeedAsync([sub], logs);

        public async Task SeedAsync(
            IReadOnlyCollection<WebhookSubscription> subs,
            IReadOnlyCollection<WebhookDeliveryLog> logs
        )
        {
            await using var db = CreateDb(tenantId: null);
            db.WebhookSubscriptions.AddRange(subs);
            db.WebhookDeliveryLogs.AddRange(logs);
            await db.SaveChangesAsync();
        }

        public ServiceProvider BuildJobProvider(
            IWebhookDeliveryEngine engine,
            IWebhookHostEnvironmentResolver envResolver
        )
        {
            var services = new ServiceCollection();
            services.AddScoped<IntegrationsDbContext>(_ => CreateDb(tenantId: null));
            services.AddScoped<ITenantHierarchyService>(_ =>
                Substitute.For<ITenantHierarchyService>()
            );
            services.AddScoped<IWebhookRepository, WebhookRepository>();
            services.AddScoped<IWebhookUnitOfWork>(sp =>
                new IntegrationsUnitOfWork(sp.GetRequiredService<IntegrationsDbContext>())
            );
            services.AddSingleton(engine);
            services.AddSingleton(envResolver);
            return services.BuildServiceProvider();
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }

    private sealed class TestIntegrationsDbContext(
        DbContextOptions<TestIntegrationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    ) : IntegrationsDbContext(options, databaseOptions, currentUser);
}
