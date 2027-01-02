using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Features.Webhooks.Queries;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Authorization;

namespace Core.Application.Tests.Features.Webhooks;

public sealed class WebhookSecurityAndFeatureTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void AllWebhookQueries_ShouldImplementIRequireFeature_IntegrationsWebhooksEnabled()
    {
        IRequireFeature[] queries =
        [
            new GetWebhookSubscriptionsQuery(),
            new GetWebhookSubscriptionByIdQuery("id"),
            new GetWebhookDeliveryLogsQuery("id"),
            new GetAvailableWebhookEventsQuery(),
            new GetWebhookAnalyticsQuery("id"),
            new GetWebhookDeadLettersQuery("id"),
            new GetWebhookHealthSummaryQuery(),
        ];

        queries
            .Should()
            .AllSatisfy(q => q.RequiredFeatureName.Should().Be("Integrations.Webhooks.Enabled"));
    }

    [Fact]
    public async Task GetWebhookById_ShouldReject_TenantlessNonProtectedUserAccessingGlobalWebhook()
    {
        var globalId = Guid.NewGuid();
        var repo = Substitute.For<IWebhookRepository>();
        repo.GetByIdAsync(globalId, Arg.Any<CancellationToken>())
            .Returns(
                new WebhookSubscription
                {
                    Id = globalId,
                    TenantId = null,
                    Scope = WebhookScope.PlatformOnly,
                    Url = "https://global.example.test/hook",
                    Events = ["customer_account.created"],
                    Secret = "abc",
                }
            );

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc_global").Returns(globalId);
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId);

        var handler = new GetWebhookSubscriptionByIdQueryHandler(repo, idEnc, caller, localizer);
        var result = await handler.Handle(
            new GetWebhookSubscriptionByIdQuery("enc_global"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");
    }

    [Fact]
    public async Task GetWebhookSubscriptionById_WhenDrilledInProtectedUser_RestrictsToContextTenant()
    {
        var drilledInUser = FakeCurrentUser
            .SystemProtectedUser()
            .WithId(CallerId)
            .WithPermissions(FakeCurrentUser.DrillDownPermission)
            .WithTenantContext(TenantA);

        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        var globalId = Guid.NewGuid();

        var repo = Substitute.For<IWebhookRepository>();
        repo.GetByIdAsync(tenantAId, Arg.Any<CancellationToken>())
            .Returns(
                new WebhookSubscription
                {
                    Id = tenantAId,
                    TenantId = TenantA,
                    Url = "https://tenanta.example.test/hook",
                    Events = ["customer_account.created"],
                    Secret = "abc",
                }
            );
        repo.GetByIdAsync(tenantBId, Arg.Any<CancellationToken>())
            .Returns(
                new WebhookSubscription
                {
                    Id = tenantBId,
                    TenantId = TenantB,
                    Url = "https://tenantb.example.test/hook",
                    Events = ["customer_account.created"],
                    Secret = "abc",
                }
            );
        repo.GetByIdAsync(globalId, Arg.Any<CancellationToken>())
            .Returns(
                new WebhookSubscription
                {
                    Id = globalId,
                    TenantId = null,
                    Scope = WebhookScope.PlatformOnly,
                    Url = "https://global.example.test/hook",
                    Events = ["customer_account.created"],
                    Secret = "abc",
                }
            );

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc_a").Returns(tenantAId);
        idEnc.TryDecrypt("enc_b").Returns(tenantBId);
        idEnc.TryDecrypt("enc_global").Returns(globalId);
        idEnc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.ArgAt<Guid>(0)}");

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));

        var handler = new GetWebhookSubscriptionByIdQueryHandler(
            repo,
            idEnc,
            drilledInUser,
            localizer
        );

        (await handler.Handle(new GetWebhookSubscriptionByIdQuery("enc_a"), CancellationToken.None))
            .IsSuccess.Should()
            .BeTrue();

        var tenantBResult = await handler.Handle(
            new GetWebhookSubscriptionByIdQuery("enc_b"),
            CancellationToken.None
        );
        tenantBResult.IsSuccess.Should().BeFalse();
        tenantBResult.Error.Code.Should().Contain("NotFound");

        var globalResult = await handler.Handle(
            new GetWebhookSubscriptionByIdQuery("enc_global"),
            CancellationToken.None
        );
        globalResult.IsSuccess.Should().BeFalse();
        globalResult.Error.Code.Should().Contain("NotFound");
    }

    [Fact]
    public async Task PlatformCannotAccessTenantDetailsOrMutateMixedBulkResults()
    {
        var platform = FakeCurrentUser.SystemProtectedUser().WithId(CallerId);
        var owned = new WebhookSubscription { Id = Guid.NewGuid(), TenantId = null, IsActive = true };
        var foreign = new WebhookSubscription { Id = Guid.NewGuid(), TenantId = TenantA, IsActive = true };
        var repo = Substitute.For<IWebhookRepository>();
        repo.GetByIdAsync(foreign.Id, Arg.Any<CancellationToken>()).Returns(foreign);
        repo.GetAllByTenantAsync(null, Arg.Any<CancellationToken>()).Returns(new List<WebhookSubscription> { owned, foreign });
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("foreign").Returns(foreign.Id);
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        var detail = new GetWebhookSubscriptionByIdQueryHandler(repo, ids, platform, localizer);
        var result = await detail.Handle(new GetWebhookSubscriptionByIdQuery("foreign"), default);
        Assert.True(result.IsFailure);
        Assert.Contains("NotFound", result.Error.Code, StringComparison.Ordinal);

        var uow = Substitute.For<IWebhookUnitOfWork>();
        var handler = new BulkToggleWebhooksCommandHandler(
            repo, uow, platform, Substitute.For<ILogger<BulkToggleWebhooksCommandHandler>>()
        );
        var bulk = await handler.Handle(new BulkToggleWebhooksCommand(false), default);
        Assert.True(bulk.IsFailure);
        Assert.True(owned.IsActive);
        Assert.True(foreign.IsActive);
        await repo.DidNotReceive().UpdateAsync(Arg.Any<WebhookSubscription>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        repo.GetAllByTenantAsync(null, Arg.Any<CancellationToken>()).Returns(new List<WebhookSubscription> { owned });
        var allowed = await handler.Handle(new BulkToggleWebhooksCommand(false), default);
        Assert.True(allowed.IsSuccess);
        Assert.False(owned.IsActive);
        Assert.True(foreign.IsActive);
        await repo.Received(1).UpdateAsync(owned, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BulkToggleAndHealth_WhenDrilledInProtectedUser_ScopeToContextTenantInsteadOfNull()
    {
        var repo = Substitute.For<IWebhookRepository>();
        repo.GetAllByTenantAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new List<WebhookSubscription>());
        repo.GetHealthSummaryAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new WebhookHealthSummary(0, 0, 0, 100d, 0, 0, 0, 0, 0, 0d));

        var uow = Substitute.For<IWebhookUnitOfWork>();
        var logger = Substitute.For<ILogger<BulkToggleWebhooksCommandHandler>>();
        var drilledInUser = FakeCurrentUser
            .SystemProtectedUser()
            .WithId(CallerId)
            .WithPermissions(FakeCurrentUser.DrillDownPermission)
            .WithTenantContext(TenantA);

        var bulkHandler = new BulkToggleWebhooksCommandHandler(repo, uow, drilledInUser, logger);
        var healthHandler = new GetWebhookHealthSummaryQueryHandler(repo, drilledInUser);

        var bulkResult = await bulkHandler.Handle(
            new BulkToggleWebhooksCommand(true),
            CancellationToken.None
        );
        var healthResult = await healthHandler.Handle(
            new GetWebhookHealthSummaryQuery(),
            CancellationToken.None
        );

        bulkResult.IsSuccess.Should().BeTrue();
        healthResult.IsSuccess.Should().BeTrue();
        await repo.Received(1).GetAllByTenantAsync(TenantA, Arg.Any<CancellationToken>());
        await repo.Received(1).GetHealthSummaryAsync(TenantA, Arg.Any<CancellationToken>());
    }
}
