using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Features.Webhooks.Queries;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionDashboard;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.Tenant;
using Identity.Domain.Interfaces;
using Marketplace.Application.Queries;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Authorization refusal tests for cross-tenant dashboard MRR isolation, webhook null==null IDOR
/// and wildcard elimination, platform-only system settings, and marketplace app purchase isolation.
/// </summary>
public sealed class ModuleSecurityRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private readonly FakeIdEncryptionService _enc = new();

    // ── Subscription Dashboard MRR Isolation ───────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(GetSubscriptionDashboardQueryHandler),
        "refuses tenantless callers lacking IsSystemProtectedUser and dashboard.view_system"
    )]
    public async Task GetSubscriptionDashboard_ShouldRefuse_TenantlessNonPlatformCaller()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .WithPermissions("dashboard.view");

        var handler = new GetSubscriptionDashboardQueryHandler(repo, caller, dataScope);
        var result = await handler.Handle(
            new GetSubscriptionDashboardQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Dashboard.GlobalAccessDenied");
        await repo.DidNotReceive().GetAllActiveAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetSubscriptionDashboard_ShouldScopeTenantCaller_AndNeverCallGetAllActive()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetActiveByTenantIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<TenantSubscription>());

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("dashboard.view", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("dashboard.view", "dashboard.view_system");

        var handler = new GetSubscriptionDashboardQueryHandler(repo, caller, dataScope);
        var result = await handler.Handle(
            new GetSubscriptionDashboardQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await repo.DidNotReceive().GetAllActiveAsync(Arg.Any<CancellationToken>());
        await repo.Received(1)
            .GetActiveByTenantIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(TenantA)),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetSubscriptionDashboard_ShouldScopeDrilledInProtectedUser_ToContextTenant()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetActiveByTenantIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<TenantSubscription>());

        var dataScope = Substitute.For<IDataScopeService>();
        var caller = FakeCurrentUser
            .SystemProtectedUser()
            .WithId(CallerId)
            .WithPermissions(FakeCurrentUser.DrillDownPermission)
            .WithTenantContext(TenantB);

        var handler = new GetSubscriptionDashboardQueryHandler(repo, caller, dataScope);
        var result = await handler.Handle(
            new GetSubscriptionDashboardQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await repo.DidNotReceive().GetAllActiveAsync(Arg.Any<CancellationToken>());
        await repo.Received(1)
            .GetActiveByTenantIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(TenantB)),
                Arg.Any<CancellationToken>()
            );
    }

    // ── Webhooks null == null IDOR & Wildcard Elimination ──────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateWebhookSubscriptionCommandHandler),
        "refuses tenantless non-protected callers from creating webhooks"
    )]
    public async Task CreateWebhook_ShouldRefuse_TenantlessNonProtectedUser()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var uow = Substitute.For<IWebhookUnitOfWork>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        var secretProtector = Substitute.For<IWebhookSecretProtector>();
        var logger = Substitute.For<ILogger<CreateWebhookSubscriptionCommandHandler>>();
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId);

        var handler = new CreateWebhookSubscriptionCommandHandler(
            repo,
            uow,
            caller,
            _enc,
            featureChecker,
            secretProtector,
            logger
        );
        var result = await handler.Handle(
            new CreateWebhookSubscriptionCommand(
                "https://example.com/hook",
                null,
                ["customer_account.created"]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Webhook.Unauthorized");
        await repo.DidNotReceive()
            .AddAsync(Arg.Any<WebhookSubscription>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetWebhookSubscriptionById_ShouldReject_TenantlessNonProtectedUserOnGlobalWebhook()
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
        var tenantlessNonProtected = FakeCurrentUser.Authenticated().WithId(CallerId);

        var handler = new GetWebhookSubscriptionByIdQueryHandler(
            repo,
            idEnc,
            tenantlessNonProtected,
            localizer
        );
        var result = await handler.Handle(
            new GetWebhookSubscriptionByIdQuery("enc_global"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetWebhookSubscriptionsQueryHandler),
        "refuses tenantless non-protected callers instead of passing scopeTenantId=null wildcard"
    )]
    public async Task GetWebhookSubscriptions_ShouldRefuse_TenantlessNonProtectedUser()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId);
        var handler = new GetWebhookSubscriptionsQueryHandler(repo, _enc, caller);

        var result = await handler.Handle(
            new GetWebhookSubscriptionsQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Webhook.Unauthorized");
        await repo.DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetWebhookHealthSummaryQueryHandler),
        "refuses tenantless non-protected callers instead of passing scopeTenantId=null wildcard"
    )]
    public async Task GetWebhookHealthSummary_ShouldRefuse_TenantlessNonProtectedUser()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId);
        var handler = new GetWebhookHealthSummaryQueryHandler(repo, caller);

        var result = await handler.Handle(
            new GetWebhookHealthSummaryQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Webhook.Unauthorized");
        await repo.DidNotReceive()
            .GetHealthSummaryAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(BulkToggleWebhooksCommandHandler),
        "refuses tenantless non-protected callers instead of toggling all tenants via scopeTenantId=null"
    )]
    public async Task BulkToggleWebhooks_ShouldRefuse_TenantlessNonProtectedUser()
    {
        var repo = Substitute.For<IWebhookRepository>();
        var uow = Substitute.For<IWebhookUnitOfWork>();
        var logger = Substitute.For<ILogger<BulkToggleWebhooksCommandHandler>>();
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId);
        var handler = new BulkToggleWebhooksCommandHandler(repo, uow, caller, logger);

        var result = await handler.Handle(
            new BulkToggleWebhooksCommand(IsActive: false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Webhook.Unauthorized");
        await repo.DidNotReceive()
            .GetAllByTenantAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    // ── Platform SystemSettings Isolation ──────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(GetSystemSettingsQueryHandler),
        "refuses tenant callers and drilled-in users from reading global system settings"
    )]
    public async Task GetSystemSettings_ShouldRefuse_TenantUserEvenIfPermissionClaimed()
    {
        var repo = Substitute.For<ICustomizationRepository>();
        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("system_settings.view", "tenants.update");

        var handler = new GetSystemSettingsQueryHandler(repo, tenantCaller);
        var result = await handler.Handle(new GetSystemSettingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("SystemSettings.PlatformUserRequired");
        await repo.DidNotReceive().GetSystemSettingsAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetSystemSettings_ShouldRefuse_DrilledInPlatformUser()
    {
        var repo = Substitute.For<ICustomizationRepository>();
        var drilledInCaller = FakeCurrentUser
            .SystemProtectedUser()
            .WithId(CallerId)
            .WithPermissions(FakeCurrentUser.DrillDownPermission, "system_settings.view")
            .WithTenantContext(TenantA);

        var handler = new GetSystemSettingsQueryHandler(repo, drilledInCaller);
        var result = await handler.Handle(new GetSystemSettingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("SystemSettings.PlatformUserRequired");
    }

    [Fact]
    public async Task GetSystemSettings_ShouldAllow_UnDrilledPlatformUserWithPermission()
    {
        var repo = Substitute.For<ICustomizationRepository>();
        var platformUser = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .WithPermissions("system_settings.view");

        var handler = new GetSystemSettingsQueryHandler(repo, platformUser);
        var result = await handler.Handle(new GetSystemSettingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await repo.Received(1).GetSystemSettingsAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateSystemSettingsCommandHandler),
        "refuses tenant callers and callers lacking system_settings.update from mutating global settings"
    )]
    public async Task UpdateSystemSettings_ShouldRefuse_TenantUserAndDrilledInUser()
    {
        var repo = Substitute.For<ICustomizationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("system_settings.update", "tenants.update");

        var handler = new UpdateSystemSettingsCommandHandler(repo, uow, tenantCaller);
        var result = await handler.Handle(
            new UpdateSystemSettingsCommand(DefaultCompanyName: "Hijacked"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("SystemSettings.PlatformUserRequired");
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Marketplace App Purchases Tenant Isolation ─────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(GetAppPurchasesQueryHandler),
        "refuses cross-tenant purchase lookup and tenantless non-protected callers"
    )]
    public async Task GetAppPurchases_ShouldRefuse_CrossTenantRequest()
    {
        var repo = Substitute.For<IAppPurchaseRepository>();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("apppurchases.view");

        var handler = new GetAppPurchasesQueryHandler(repo, _enc, caller);
        var result = await handler.Handle(
            new GetAppPurchasesQuery(1, 20, TenantB),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Marketplace.CrossTenantPurchaseAccessDenied");
        await repo.DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetAppPurchases_ShouldRefuse_TenantlessNonProtectedUser()
    {
        var repo = Substitute.For<IAppPurchaseRepository>();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .WithPermissions("apppurchases.view");

        var handler = new GetAppPurchasesQueryHandler(repo, _enc, caller);
        var result = await handler.Handle(
            new GetAppPurchasesQuery(1, 20, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Marketplace.TenantContextRequired");
    }

    [Fact]
    public async Task GetAppPurchases_ShouldForceCallerTenantId_WhenTenantOmitsFilter()
    {
        var repo = Substitute.For<IAppPurchaseRepository>();
        repo.GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((new List<AppPurchase>(), 0));

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("apppurchases.view");

        var handler = new GetAppPurchasesQueryHandler(repo, _enc, caller);
        var result = await handler.Handle(
            new GetAppPurchasesQuery(1, 20, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await repo.Received(1).GetPagedAsync(1, 20, TenantA, Arg.Any<CancellationToken>());
    }
}
