using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Xunit;

namespace Venue.Application.Tests.Commands;

public sealed class GuestCancellationFeatureGateTests
{
    [Fact]
    public async Task Cancellation_is_rejected_when_guest_experience_entitlement_is_disabled()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Venue.GuestExperience.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var localizer = Substitute.For<ILocalizer>();
        localizer["feature.notAvailable"].Returns("Feature unavailable");

        var behavior = new FeatureCheckBehavior<
            CancelGuestReservationCommand,
            Result<CancelGuestReservationResponse>
        >(featureChecker, currentUser, localizer);

        var handlerInvoked = false;
        RequestHandlerDelegate<Result<CancelGuestReservationResponse>> next = () =>
        {
            handlerInvoked = true;
            return Task.FromResult(
                Result.Success(new CancelGuestReservationResponse("RES-1", "Cancelled"))
            );
        };

        var result = await behavior.Handle(
            new CancelGuestReservationCommand(null!, null, null),
            next,
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        handlerInvoked.Should().BeFalse();
        await featureChecker
            .Received(1)
            .IsEnabledAsync(
                tenantId,
                "Venue.GuestExperience.Enabled",
                Arg.Any<CancellationToken>()
            );
    }
}
