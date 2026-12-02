using System.Reflection;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Entitlements.Application.Commands.Billing.CancelStripeSubscription;
using Entitlements.Application.DTOs;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Verifies controller-boundary tenant isolation on <see cref="BillingController"/> for
/// subscription cancellation and platform-only dashboard enforcement.
/// </summary>
public sealed class BillingControllerTenantGuardTests
{
    [Fact]
    public async Task CancelGatewaySubscription_DeniesCrossTenantTargetBeforeDispatchingCommand()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var mediator = Substitute.For<ISender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-tenant-b").Returns(tenantB);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.IsMembershipContext.Returns(false);
        currentUser.TenantId.Returns(tenantA);
        currentUser.EffectiveTenantId.Returns(tenantA);

        var permissionChecker = Substitute.For<IPermissionChecker>();
        permissionChecker
            .CanAccessTenantAsync(tenantB, Arg.Any<CancellationToken>())
            .Returns(false);

        var controller = new BillingController(
            mediator,
            idEncryption,
            permissionChecker,
            currentUser
        );

        var actionResult = await controller.CancelGatewaySubscription(
            "enc-tenant-b",
            new CancelGatewaySubscriptionRequest(true),
            CancellationToken.None
        );

        var objectResult = actionResult as ObjectResult;
        objectResult.Should().NotBeNull();
        objectResult!.StatusCode.Should().Be(403);
        await mediator
            .DidNotReceiveWithAnyArgs()
            .Send(Arg.Any<CancelStripeSubscriptionCommand>(), default);
    }

    [Fact]
    public void GetDashboard_RequiresPlatformAdminOnlyAttribute()
    {
        var method = typeof(BillingController).GetMethod(nameof(BillingController.GetDashboard));
        method.Should().NotBeNull();
        method!
            .GetCustomAttributes<PlatformAdminOnlyAttribute>(inherit: true)
            .Should()
            .ContainSingle();
    }
}
