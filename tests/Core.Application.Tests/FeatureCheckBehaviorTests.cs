using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Marketplace.Application.Commands.UpdateMarketplaceCommissionRate;
using Marketplace.Application.Queries;
using NSubstitute;
using WorkManagement.Application.Queries;

namespace Core.Application.Tests;

/// <summary>
/// Regression tests verifying delegated tenantless Platform User access on
/// <c>Marketplace.Enabled</c> singleton operations while preserving strict tenant feature
/// enforcement under <c>X-Tenant-Context</c> and for non-platform features (SCRIPE-832).
/// </summary>
public sealed class FeatureCheckBehaviorTests
{
    private static ICurrentUser CreateDelegatedPlatformUser(Guid? contextTenantId = null)
    {
        var user = Substitute.For<ICurrentUser>();
        user.ClaimTenantId.Returns((Guid?)null);
        user.TenantId.Returns(contextTenantId);
        user.IsMembershipContext.Returns(false);
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        user.IsSuperUser.Returns(false);
        user.IsSystemProtectedUser.Returns(false);
        return user;
    }

    [Fact]
    public async Task DelegatedTenantlessPlatformUser_ShouldBypassMarketplaceEnabled_ForCommissionCommandAndQuery()
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        var localizer = Substitute.For<ILocalizer>();
        var currentUser = CreateDelegatedPlatformUser(contextTenantId: null);

        var cmdBehavior = new FeatureCheckBehavior<UpdateMarketplaceCommissionRateCommand, Result>(
            featureChecker,
            currentUser,
            localizer
        );
        var cmdRes = await cmdBehavior.Handle(
            new UpdateMarketplaceCommissionRateCommand(0.12m),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );
        cmdRes.IsSuccess.Should().BeTrue();

        var queryBehavior = new FeatureCheckBehavior<
            GetMarketplaceCommissionSettingsQuery,
            Result<MarketplaceCommissionSettingsResponse>
        >(featureChecker, currentUser, localizer);
        var queryRes = await queryBehavior.Handle(
            new GetMarketplaceCommissionSettingsQuery(),
            () => Task.FromResult(Result.Success(new MarketplaceCommissionSettingsResponse(0.12m))),
            CancellationToken.None
        );
        queryRes.IsSuccess.Should().BeTrue();

        await featureChecker
            .DidNotReceive()
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DelegatedPlatformUser_WithTenantContext_ShouldStillEnforceMarketplaceEnabled()
    {
        var tenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Marketplace.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        var localizer = Substitute.For<ILocalizer>();
        localizer["feature.notAvailable"].Returns("Feature unavailable");
        var currentUser = CreateDelegatedPlatformUser(contextTenantId: tenantId);

        var behavior = new FeatureCheckBehavior<UpdateMarketplaceCommissionRateCommand, Result>(
            featureChecker,
            currentUser,
            localizer
        );
        var result = await behavior.Handle(
            new UpdateMarketplaceCommissionRateCommand(0.12m),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await featureChecker
            .Received(1)
            .IsEnabledAsync(tenantId, "Marketplace.Enabled", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DelegatedTenantlessPlatformUser_ShouldRemainBlocked_ForTenantScopedModuleFeatures()
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        var localizer = Substitute.For<ILocalizer>();
        var currentUser = CreateDelegatedPlatformUser(contextTenantId: null);

        var behavior = new FeatureCheckBehavior<
            GetWorkItemByIdQuery,
            Result<WorkManagement.Application.DTOs.WorkItemResponse>
        >(featureChecker, currentUser, localizer);
        var result = await behavior.Handle(
            new GetWorkItemByIdQuery("enc-id"),
            () => throw new InvalidOperationException("Handler must not execute"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await featureChecker
            .DidNotReceive()
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TenantBoundUser_WithoutTenantContext_ShouldRemainBlocked_ForMarketplaceEnabled()
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        var localizer = Substitute.For<ILocalizer>();
        var user = Substitute.For<ICurrentUser>();
        user.ClaimTenantId.Returns(Guid.NewGuid());
        user.TenantId.Returns((Guid?)null);
        user.IsMembershipContext.Returns(false);
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        user.IsSuperUser.Returns(false);
        user.IsSystemProtectedUser.Returns(false);

        var behavior = new FeatureCheckBehavior<UpdateMarketplaceCommissionRateCommand, Result>(
            featureChecker,
            user,
            localizer
        );
        var result = await behavior.Handle(
            new UpdateMarketplaceCommissionRateCommand(0.12m),
            () => throw new InvalidOperationException("Handler must not execute"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }
}
