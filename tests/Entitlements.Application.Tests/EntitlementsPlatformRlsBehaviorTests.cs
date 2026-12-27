using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Behaviors;
using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;
using Entitlements.Application.Commands.Onboarding.SubmitOnboardingAnswer;
using Entitlements.Application.Commands.Promotions.ValidateTenantPromotionCode;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Commands.TenantPlans.DeleteTenantPlan;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Billing.GetSignupCheckoutStatus;
using Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;
using Entitlements.Application.Queries.TenantPlans.GetPublicTenantPlans;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Entitlements.Application.Tests;

/// <summary>
/// Verifies RLS elevation security boundaries for Entitlements Platform User requests
/// (<see cref="PlatformEntitlementsRlsElevationBehavior{TRequest, TResponse}"/>) and anonymous
/// storefront, webhook, signup, and onboarding handlers.
/// </summary>
public sealed class EntitlementsPlatformRlsBehaviorTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb2");

    private static ICurrentUser BuildPlatformUser(
        string? permission = null,
        bool isProtected = false,
        bool isMembership = false,
        Guid? effectiveTenantId = null
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        user.ClaimTenantId.Returns((Guid?)null);
        user.EffectiveTenantId.Returns(effectiveTenantId);
        user.IsMembershipContext.Returns(isMembership);
        user.IsSystemProtectedUser.Returns(isProtected);
        if (permission is not null)
            user.HasPermission(permission).Returns(true);
        return user;
    }

    [Fact]
    public async Task Behavior_OpensAndDisposesPlatformCrossTenant_ForAuthorizedPlatformUser()
    {
        var currentUser = BuildPlatformUser(permission: "subscriptions.view");
        var handle = Substitute.For<IDisposable>();
        var elevation = Substitute.For<IRlsElevationScope>();
        elevation.Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>()).Returns(handle);

        var behavior = new PlatformEntitlementsRlsElevationBehavior<
            GetAllSubscriptionsQuery,
            Result<List<GlobalSubscriptionItem>>
        >(currentUser, elevation);

        var result = await behavior.Handle(
            new GetAllSubscriptionsQuery(),
            () => Task.FromResult(Result.Success(new List<GlobalSubscriptionItem>())),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        elevation
            .Received(1)
            .Begin(
                RlsElevationReason.PlatformCrossTenant,
                Arg.Is<string>(s =>
                    s.Contains("GetAllSubscriptionsQuery") && s.Contains("subscriptions.view")
                )
            );
        handle.Received(1).Dispose();
    }

    [Fact]
    public async Task Behavior_NeverElevates_ForTenantScopedUser()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsOperationalUser.Returns(true);
        currentUser.IsSuperUser.Returns(true);
        currentUser.ClaimTenantId.Returns(TenantA);
        currentUser.EffectiveTenantId.Returns(TenantA);
        currentUser.HasPermission("subscriptions.assign").Returns(true);

        var elevation = Substitute.For<IRlsElevationScope>();
        var behavior = new PlatformEntitlementsRlsElevationBehavior<
            AssignEditionCommand,
            Result<string>
        >(currentUser, elevation);

        await behavior.Handle(
            new AssignEditionCommand("t", "e", null, null),
            () => Task.FromResult(Result.Success("ok")),
            CancellationToken.None
        );

        elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);
    }

    [Fact]
    public async Task Behavior_NeverElevates_ForStandingMembershipOrMissingPermission()
    {
        var membershipUser = BuildPlatformUser(
            permission: "subscriptions.assign",
            isMembership: true,
            effectiveTenantId: TenantA
        );
        var unpermittedUser = BuildPlatformUser(permission: "invoices.view");
        var elevation = Substitute.For<IRlsElevationScope>();

        var b1 = new PlatformEntitlementsRlsElevationBehavior<AssignEditionCommand, Result<string>>(
            membershipUser,
            elevation
        );
        var b2 = new PlatformEntitlementsRlsElevationBehavior<AssignEditionCommand, Result<string>>(
            unpermittedUser,
            elevation
        );

        await b1.Handle(
            new AssignEditionCommand("t", "e", null, null),
            () => Task.FromResult(Result.Success("ok")),
            CancellationToken.None
        );
        await b2.Handle(
            new AssignEditionCommand("t", "e", null, null),
            () => Task.FromResult(Result.Success("ok")),
            CancellationToken.None
        );

        elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);
    }

    [Fact]
    public async Task Behavior_RespectsAllowDuringDrillDownFlag()
    {
        var drilledUser = BuildPlatformUser(
            permission: "subscriptions.view",
            effectiveTenantId: TenantA
        );
        drilledUser.HasPermission("subscriptions.assign").Returns(true);

        var elevation = Substitute.For<IRlsElevationScope>();
        var handle = Substitute.For<IDisposable>();
        elevation.Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>()).Returns(handle);

        // Platform-wide listing (AllowDuringDrillDown = false) must NOT elevate during drill-down.
        var listBehavior = new PlatformEntitlementsRlsElevationBehavior<
            GetAllSubscriptionsQuery,
            Result<List<GlobalSubscriptionItem>>
        >(drilledUser, elevation);
        await listBehavior.Handle(
            new GetAllSubscriptionsQuery(),
            () => Task.FromResult(Result.Success(new List<GlobalSubscriptionItem>())),
            CancellationToken.None
        );
        elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);

        // Target-tenant command (AllowDuringDrillDown = true) elevates for authorized platform user.
        var assignBehavior = new PlatformEntitlementsRlsElevationBehavior<
            AssignEditionCommand,
            Result<string>
        >(drilledUser, elevation);
        await assignBehavior.Handle(
            new AssignEditionCommand("t", "e", null, null),
            () => Task.FromResult(Result.Success("ok")),
            CancellationToken.None
        );
        elevation.Received(1).Begin(RlsElevationReason.PlatformCrossTenant, Arg.Any<string>());
        handle.Received(1).Dispose();
    }

    [Fact]
    public async Task Behavior_NeverElevates_ForNonOptedInTenantSelfServiceRequest()
    {
        var platformUser = BuildPlatformUser(isProtected: true);
        var elevation = Substitute.For<IRlsElevationScope>();
        var behavior = new PlatformEntitlementsRlsElevationBehavior<
            DeleteTenantPlanCommand,
            Result
        >(platformUser, elevation);

        await behavior.Handle(
            new DeleteTenantPlanCommand("p1", "t1"),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);
    }

    [Fact]
    public async Task ProcessConnectWebhook_ElevatesStrictlyAfterSignatureVerification()
    {
        var connectService = Substitute.For<IStripeConnectService>();
        var localizer = Substitute.For<ILocalizer>();
        localizer["stripeConnect.invalidWebhookSignature"].Returns("Invalid signature");
        var elevation = Substitute.For<IRlsElevationScope>();
        var handle = Substitute.For<IDisposable>();
        elevation.Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>()).Returns(handle);

        var handler = new ProcessConnectWebhookCommandHandler(
            Substitute.For<ITenantStripeAccountRepository>(),
            Substitute.For<IPlatformCommissionRepository>(),
            Substitute.For<IConnectCommissionRateResolver>(),
            Substitute.For<ICustomerAccountSubscriptionRepository>(),
            Substitute.For<IStripeEventLogRepository>(),
            connectService,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IPublisher>(),
            localizer,
            NullLogger<ProcessConnectWebhookCommandHandler>.Instance,
            elevation
        );

        // Invalid signature -> no elevation.
        connectService
            .VerifyAndParseWebhook(Arg.Any<string>(), Arg.Any<string>())
            .Returns((ConnectWebhookEvent?)null);
        var failed = await handler.Handle(
            new ProcessConnectWebhookCommand("{}", "bad"),
            CancellationToken.None
        );
        failed.IsFailure.Should().BeTrue();
        elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);

        // Valid signature -> WebhookIngress elevation opened and disposed.
        connectService
            .VerifyAndParseWebhook(Arg.Any<string>(), Arg.Any<string>())
            .Returns(new ConnectWebhookEvent("evt_1", "unknown.event", null, null, null, null));
        var ok = await handler.Handle(
            new ProcessConnectWebhookCommand("{}", "good"),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        elevation.Received(1).Begin(RlsElevationReason.WebhookIngress, Arg.Any<string>());
        handle.Received(1).Dispose();
    }

    [Fact]
    public async Task AnonymousStorefrontAndOnboardingHandlers_OpenPreAuthLookup()
    {
        var elevation = Substitute.For<IRlsElevationScope>();
        var handle = Substitute.For<IDisposable>();
        elevation.Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>()).Returns(handle);

        var tenantInfo = Substitute.For<ITenantInfoResolver>();
        tenantInfo
            .GetByCodeAsync("acme", Arg.Any<CancellationToken>())
            .Returns(new TenantBasicInfo(TenantA, "Acme", "acme"));
        var planRepo = Substitute.For<ITenantPlanRepository>();
        planRepo
            .GetPublicActivePlansAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<TenantPlan>());

        var plansHandler = new GetPublicTenantPlansQueryHandler(
            planRepo,
            tenantInfo,
            Substitute.For<IIdEncryptionService>(),
            elevation
        );
        var plansResult = await plansHandler.Handle(
            new GetPublicTenantPlansQuery("acme", "en"),
            CancellationToken.None
        );
        plansResult.IsSuccess.Should().BeTrue();

        var promoRepo = Substitute.For<ITenantPlanPromotionRepository>();
        promoRepo
            .GetByCodeAsync(TenantA, "SAVE20", Arg.Any<CancellationToken>())
            .Returns(
                new TenantPlanPromotion
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantA,
                    Code = "SAVE20",
                    IsActive = true,
                    StartsAt = DateTime.UtcNow.AddDays(-1),
                }
            );
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns("enc");
        var anonUser = Substitute.For<ICurrentUser>();
        anonUser.IsAuthenticated.Returns(false);

        var promoHandler = new ValidateTenantPromotionCodeCommandHandler(
            promoRepo,
            enc,
            Substitute.For<ILocalizer>(),
            anonUser,
            elevation,
            tenantInfo
        );
        var promoResult = await promoHandler.Handle(
            new ValidateTenantPromotionCodeCommand(null, "save20", null, "acme"),
            CancellationToken.None
        );
        promoResult.IsSuccess.Should().BeTrue();

        var checkoutRepo = Substitute.For<IPendingSignupSessionRepository>();
        var statusHandler = new GetSignupCheckoutStatusQueryHandler(
            checkoutRepo,
            anonUser,
            elevation
        );
        await statusHandler.Handle(
            new GetSignupCheckoutStatusQuery("cs_test_123"),
            CancellationToken.None
        );

        var answerHandler = new SubmitOnboardingAnswerCommandHandler(
            Substitute.For<ISignupSessionAnswerRepository>(),
            Substitute.For<IEntitlementsUnitOfWork>(),
            anonUser,
            elevation
        );
        var answerResult = await answerHandler.Handle(
            new SubmitOnboardingAnswerCommand("sess_1", "business_type", "{\"v\":\"club\"}"),
            CancellationToken.None
        );
        answerResult.IsSuccess.Should().BeTrue();

        elevation.Received(4).Begin(RlsElevationReason.PreAuthLookup, Arg.Any<string>());
        handle.Received(4).Dispose();
    }

    [Fact]
    public async Task ValidateTenantPromotionCode_DeniesCrossTenantForAuthenticatedCallerWithoutElevation()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-tenant-b").Returns(TenantB);
        var authUser = Substitute.For<ICurrentUser>();
        authUser.IsAuthenticated.Returns(true);
        authUser.EffectiveTenantId.Returns(TenantA);
        var elevation = Substitute.For<IRlsElevationScope>();

        var handler = new ValidateTenantPromotionCodeCommandHandler(
            Substitute.For<ITenantPlanPromotionRepository>(),
            enc,
            Substitute.For<ILocalizer>(),
            authUser,
            elevation
        );

        var result = await handler.Handle(
            new ValidateTenantPromotionCodeCommand("enc-tenant-b", "SAVE20", null),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        elevation.DidNotReceiveWithAnyArgs().Begin(default, default!);
    }
}
