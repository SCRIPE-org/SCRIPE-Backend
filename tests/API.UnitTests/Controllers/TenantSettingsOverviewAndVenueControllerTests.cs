using System.Reflection;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using global::Identity.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Route, PBAC, rate-limit, and concurrency forwarding tests for governed
/// <c>/overview</c> layout and Venue operational scope endpoints on <see cref="TenantSettingsController"/>.
/// </summary>
public sealed class TenantSettingsOverviewAndVenueControllerTests
{
    [Fact]
    public void OverviewAndVenueEndpoints_ShouldEnforceExpectedRoutesPermissionsAndRateLimits()
    {
        var getOverview = typeof(TenantSettingsController).GetMethod(
            nameof(TenantSettingsController.GetOverviewLayout)
        )!;
        getOverview.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("overview-layout");
        getOverview
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("tenant_settings.view");
        getOverview
            .GetCustomAttribute<EnableRateLimitingAttribute>()!
            .PolicyName.Should()
            .Be("read-api");

        var putOverview = typeof(TenantSettingsController).GetMethod(
            nameof(TenantSettingsController.UpdateOverviewLayout)
        )!;
        putOverview.GetCustomAttribute<HttpPutAttribute>()!.Template.Should().Be("overview-layout");
        putOverview
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("tenant_settings.update");
        putOverview
            .GetCustomAttribute<EnableRateLimitingAttribute>()!
            .PolicyName.Should()
            .Be("mutation-api");

        var getVenue = typeof(TenantSettingsController).GetMethod(
            nameof(TenantSettingsController.GetVenueScopeMode)
        )!;
        getVenue.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("venue-scope-mode");
        getVenue
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("tenant_settings.view");
        getVenue
            .GetCustomAttribute<EnableRateLimitingAttribute>()!
            .PolicyName.Should()
            .Be("read-api");

        var putVenue = typeof(TenantSettingsController).GetMethod(
            nameof(TenantSettingsController.UpdateVenueScopeMode)
        )!;
        putVenue.GetCustomAttribute<HttpPutAttribute>()!.Template.Should().Be("venue-scope-mode");
        putVenue
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("tenant_security_policy.update");
        putVenue
            .GetCustomAttribute<EnableRateLimitingAttribute>()!
            .PolicyName.Should()
            .Be("mutation-api");
    }

    [Fact]
    public async Task OverviewAndVenueEndpoints_ForwardRowVersionStepUp_AndMap409()
    {
        var mediator = Substitute.For<ISender>();
        byte[] rv = [1, 2, 3, 4];
        UpdateCurrentTenantVenueScopeModeCommand? capturedVenue = null;

        mediator
            .Send(
                Arg.Do<UpdateCurrentTenantVenueScopeModeCommand>(c => capturedVenue = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new TenantVenueScopeModeDto(
                        VenueOperatorScopeMode.Restricted,
                        VenueOperatorScopeMode.Restricted,
                        [5, 6, 7, 8]
                    )
                )
            );
        mediator
            .Send(Arg.Any<UpdateCurrentTenantOverviewLayoutCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<TenantOverviewLayoutDto>(
                    Error.Conflict("CONCURRENCY_CONFLICT", "Stale token")
                )
            );

        var controller = new TenantSettingsController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var venueOk = await controller.UpdateVenueScopeMode(
            new UpdateTenantVenueScopeModeRequest(
                OperationalScopeMode: VenueOperatorScopeMode.Restricted,
                RowVersion: rv,
                StepUpToken: "sudo-456"
            )
        );
        venueOk.Should().BeOfType<OkObjectResult>();
        capturedVenue.Should().NotBeNull();
        capturedVenue!.VenueOperatorScopeMode.Should().Be(VenueOperatorScopeMode.Restricted);
        capturedVenue.RowVersion.Should().Equal(rv);
        capturedVenue.StepUpToken.Should().Be("sudo-456");

        var overviewConflict = await controller.UpdateOverviewLayout(
            new UpdateTenantOverviewLayoutRequest(Version: 1, Widgets: [], RowVersion: rv)
        );
        overviewConflict.Should().BeOfType<ObjectResult>();
        var conflictObj = (ObjectResult)overviewConflict;
        conflictObj.StatusCode.Should().Be(StatusCodes.Status409Conflict);
    }
}
