using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Authorization;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.CreateBillingPortal;
using Entitlements.Application.Commands.Billing.CreateCheckoutSession;
using Entitlements.Application.Commands.Billing.CreatePaymentLink;
using Entitlements.Application.Queries.Analytics.GetLtvByEdition;
using Entitlements.Application.Queries.Billing.GetBillingDashboard;
using Entitlements.Application.Queries.Commissions.GetCommissionInvoices;
using Entitlements.Application.Queries.Commissions.GetCommissionLedgers;
using Entitlements.Application.Queries.Features.GetTenantEffectiveFeatures;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Verifies tenant-ownership and platform-scope isolation across Entitlements billing,
/// analytics, effective-feature, and commission handlers, including strict encrypted tenant ID
/// decoding (no silent fallback to global unfiltered queries).
/// </summary>
public sealed class EntitlementsTenantAccessIsolationTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb2");

    private static IIdEncryptionService BuildEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-tenant-a").Returns(TenantA);
        enc.TryDecrypt("enc-tenant-b").Returns(TenantB);
        enc.TryDecrypt("enc-edition-1").Returns(Guid.Parse("11111111-1111-1111-1111-111111111111"));
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>():N}");
        return enc;
    }

    private static (ICurrentUser User, IPermissionChecker Checker) BuildTenantACaller()
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.IsSystemProtectedAdmin.Returns(false);
        user.IsMembershipContext.Returns(false);
        user.TenantId.Returns(TenantA);
        user.ClaimTenantId.Returns(TenantA);
        user.EffectiveTenantId.Returns(TenantA);
        user.CanAccessTenant(TenantA).Returns(true);
        user.CanAccessTenant(TenantB).Returns(false);

        var checker = Substitute.For<IPermissionChecker>();
        checker.GetCurrentTenantId().Returns(TenantA);
        checker.CanAccessTenantAsync(TenantA, Arg.Any<CancellationToken>()).Returns(true);
        checker.CanAccessTenantAsync(TenantB, Arg.Any<CancellationToken>()).Returns(false);
        return (user, checker);
    }

    [Fact]
    public async Task CreateBillingPortal_DeniesCrossTenantTarget()
    {
        var (user, checker) = BuildTenantACaller();
        var subRepo = Substitute.For<ISubscriptionRepository>();
        var handler = new CreateBillingPortalCommandHandler(
            Substitute.For<IPaymentGatewayResolver>(),
            subRepo,
            BuildEncryption(),
            NullLogger<CreateBillingPortalCommandHandler>.Instance,
            permissionChecker: checker,
            currentUser: user
        );

        var res = await handler.Handle(
            new CreateBillingPortalCommand("enc-tenant-b", "https://app.example.com/billing"),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await subRepo.DidNotReceiveWithAnyArgs().GetActiveBaseAsync(default, default);
    }

    [Fact]
    public async Task CreateCheckoutSession_DeniesCrossTenantTarget()
    {
        var (user, checker) = BuildTenantACaller();
        var subRepo = Substitute.For<ISubscriptionRepository>();
        var handler = new CreateCheckoutSessionCommandHandler(
            Substitute.For<IPaymentGatewayResolver>(),
            subRepo,
            Substitute.For<IEditionPriceRepository>(),
            BuildEncryption(),
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IQrCodeService>(),
            Substitute.For<IEmailSender>(),
            Options.Create(new BrandingSettings()),
            NullLogger<CreateCheckoutSessionCommandHandler>.Instance,
            permissionChecker: checker,
            currentUser: user
        );

        var res = await handler.Handle(
            new CreateCheckoutSessionCommand(
                "enc-tenant-b",
                "enc-edition-1",
                "Monthly",
                "USD",
                null,
                "https://app.example.com/ok",
                "https://app.example.com/cancel"
            ),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await subRepo.DidNotReceiveWithAnyArgs().GetAllForTenantAsync(default, default);
    }

    [Fact]
    public async Task CreatePaymentLink_DeniesCrossTenantTarget()
    {
        var (user, checker) = BuildTenantACaller();
        var editionRepo = Substitute.For<IEditionRepository>();
        var handler = new CreatePaymentLinkCommandHandler(
            Substitute.For<IPaymentGatewayResolver>(),
            editionRepo,
            Substitute.For<ISubscriptionRepository>(),
            Substitute.For<ISubscriptionPricingService>(),
            BuildEncryption(),
            Substitute.For<ILocalizer>(),
            permissionChecker: checker,
            currentUser: user
        );

        var res = await handler.Handle(
            new CreatePaymentLinkCommand("enc-tenant-b", "enc-edition-1", "Monthly", "USD"),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await editionRepo.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
    }

    [Fact]
    public async Task GetTenantEffectiveFeatures_DeniesCrossTenantTarget()
    {
        var (user, checker) = BuildTenantACaller();
        var subRepo = Substitute.For<ISubscriptionRepository>();
        var handler = new GetTenantEffectiveFeaturesQueryHandler(
            subRepo,
            Substitute.For<IFeatureOverrideRepository>(),
            Substitute.For<IFeatureRepository>(),
            BuildEncryption(),
            user,
            Substitute.For<ILocalizer>(),
            permissionChecker: checker
        );

        var res = await handler.Handle(
            new GetTenantEffectiveFeaturesQuery("enc-tenant-b"),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await subRepo.DidNotReceiveWithAnyArgs().GetActiveBaseAsync(default, default);
    }

    [Fact]
    public async Task GetLtvByEdition_DeniesCrossTenantAndPlatformWideForTenantAdmin()
    {
        var (user, checker) = BuildTenantACaller();
        var subRepo = Substitute.For<ISubscriptionRepository>();
        var handler = new GetLtvByEditionQueryHandler(
            subRepo,
            Substitute.For<IEditionRepository>(),
            BuildEncryption(),
            Substitute.For<ITenantInfoResolver>(),
            permissionChecker: checker,
            currentUser: user
        );

        var crossRes = await handler.Handle(
            new GetLtvByEditionQuery(TenantB),
            CancellationToken.None
        );
        var platformRes = await handler.Handle(
            new GetLtvByEditionQuery(null),
            CancellationToken.None
        );

        crossRes.IsFailure.Should().BeTrue();
        crossRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
        platformRes.IsFailure.Should().BeTrue();
        platformRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await subRepo.DidNotReceiveWithAnyArgs().GetAllSubscriptionsAsync(default);
    }

    [Fact]
    public async Task GetBillingDashboard_DeniesTenantScopedCaller()
    {
        var (user, checker) = BuildTenantACaller();
        var subRepo = Substitute.For<ISubscriptionRepository>();
        var handler = new GetBillingDashboardQueryHandler(
            subRepo,
            Substitute.For<IInvoiceRepository>(),
            Substitute.For<IEditionRepository>(),
            BuildEncryption(),
            Substitute.For<ITenantInfoResolver>(),
            permissionChecker: checker,
            currentUser: user
        );

        var res = await handler.Handle(new GetBillingDashboardQuery("USD"), CancellationToken.None);

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await subRepo.DidNotReceiveWithAnyArgs().CountActiveAsync(default, default);
    }

    [Fact]
    public async Task GetCommissionInvoices_RejectsRawGuidAndCrossTenant_AndForcesOwnTenantWhenOmitted()
    {
        var (user, checker) = BuildTenantACaller();
        var repo = Substitute.For<ICommissionInvoiceRepository>();
        repo.GetPagedAsync(TenantA, null, null, null, 1, 20, Arg.Any<CancellationToken>())
            .Returns((Array.Empty<CommissionInvoice>(), 0));

        var handler = new GetCommissionInvoicesQueryHandler(repo, BuildEncryption(), checker, user);

        var rawGuidRes = await handler.Handle(
            new(TenantB.ToString(), 1, 20, null, null, null),
            default
        );
        var crossRes = await handler.Handle(new("enc-tenant-b", 1, 20, null, null, null), default);
        var omittedRes = await handler.Handle(new(null, 1, 20, null, null, null), default);

        rawGuidRes.IsFailure.Should().BeTrue();
        rawGuidRes.Error.Code.Should().Be(ErrorCodes.InvalidId);
        crossRes.IsFailure.Should().BeTrue();
        crossRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
        omittedRes.IsSuccess.Should().BeTrue();
        await repo.Received(1)
            .GetPagedAsync(TenantA, null, null, null, 1, 20, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetCommissionLedgers_RejectsRawGuidAndCrossTenant_AndForcesOwnTenantWhenOmitted()
    {
        var (user, checker) = BuildTenantACaller();
        var ledgerRepo = Substitute.For<ICommissionLedgerRepository>();
        var platformRepo = Substitute.For<IPlatformCommissionRepository>();
        ledgerRepo
            .GetPagedAsync(TenantA, null, null, null, null, 1, 10_000, Arg.Any<CancellationToken>())
            .Returns((Array.Empty<CommissionLedgerEntry>(), 0));
        platformRepo
            .GetByTenantIdPagedAsync(
                TenantA,
                1,
                10_000,
                null,
                null,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<PlatformCommission>(), 0));

        var handler = new GetCommissionLedgersQueryHandler(
            ledgerRepo,
            platformRepo,
            BuildEncryption(),
            checker,
            user
        );

        var rawGuidRes = await handler.Handle(
            new(TenantB.ToString(), 1, 20, null, null, null, null),
            default
        );
        var crossRes = await handler.Handle(
            new("enc-tenant-b", 1, 20, null, null, null, null),
            default
        );
        var omittedRes = await handler.Handle(new(null, 1, 20, null, null, null, null), default);

        rawGuidRes.IsFailure.Should().BeTrue();
        rawGuidRes.Error.Code.Should().Be(ErrorCodes.InvalidId);
        crossRes.IsFailure.Should().BeTrue();
        crossRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
        omittedRes.IsSuccess.Should().BeTrue();
        await platformRepo
            .DidNotReceiveWithAnyArgs()
            .GetAllPagedAsync(default, default, default, default, default, default);
        await platformRepo
            .Received(1)
            .GetByTenantIdPagedAsync(
                TenantA,
                1,
                10_000,
                null,
                null,
                null,
                Arg.Any<CancellationToken>()
            );
    }
}
