using System.Reflection;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using API.Controllers;
using API.Filters;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class AcademyOverviewControllerTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly AcademyOverviewController _controller;

    public AcademyOverviewControllerTests()
    {
        _controller = new AcademyOverviewController(_mediator);
    }

    [Fact]
    public void Controller_HasRequiredSecurityAndArchitecturalAttributes()
    {
        var type = typeof(AcademyOverviewController);

        // BelongsToModule("Academy")
        var belongsToModule = type.GetCustomAttribute<BelongsToModuleAttribute>();
        belongsToModule.Should().NotBeNull("Controller must declare BelongsToModule attribute");
        belongsToModule!.ModuleName.Should().Be("Academy");

        // [Resource("academy-overview")]
        var resource = type.GetCustomAttribute<ResourceAttribute>();
        resource
            .Should()
            .NotBeNull("Controller must declare Resource attribute for field-level security");
        resource!.ResourceName.Should().Be("academy-overview");

        // [Authorize] + [OperationalUserOnly]
        var authorizeAttributes = type.GetCustomAttributes<AuthorizeAttribute>(inherit: true);
        authorizeAttributes.Should().NotBeEmpty("Controller must require authentication");
        type.GetCustomAttribute<OperationalUserOnlyAttribute>()
            .Should()
            .NotBeNull("Controller must enforce OperationalUserOnly authorization");

        // [EnableRateLimiting("per-user")]
        var rateLimiting = type.GetCustomAttribute<EnableRateLimitingAttribute>();
        rateLimiting.Should().NotBeNull("Controller must enforce per-user rate limiting");
        rateLimiting!.PolicyName.Should().Be("per-user");
    }

    [Fact]
    public void GetOverviewAction_EnforcesAcademyOverviewViewPermission()
    {
        var method = typeof(AcademyOverviewController).GetMethod(
            nameof(AcademyOverviewController.GetOverview)
        );
        method.Should().NotBeNull();

        var permAttr = method!.GetCustomAttribute<PermissionRequiredAttribute>();
        permAttr.Should().NotBeNull("GetOverview must declare [PermissionRequired]");
        permAttr!.Permission.Should().Be("academy-overview.view");
    }

    [Fact]
    public async Task GetOverview_WhenSuccessful_ReturnsOkWithOverviewDto()
    {
        var expectedResponse = new AcademyOverviewResponse(
            IsEnabled: true,
            TenantId: Guid.NewGuid().ToString(),
            MaxAthletes: 100,
            MaxPrograms: 10,
            MaxTrainingGroups: 20,
            ActiveProgramsCount: 0,
            ActiveOfferingsCount: 0,
            ActiveEnrollmentsCount: 0,
            PendingTrialsCount: 0,
            ConfiguredFeatures: new[] { "Programs", "Offerings" },
            StatusMessage: "Operational"
        );

        _mediator
            .Send(Arg.Any<GetAcademyOverviewQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result<AcademyOverviewResponse>.Success(expectedResponse));

        var actionResult = await _controller.GetOverview(CancellationToken.None);

        var okResult = actionResult as OkObjectResult;
        okResult.Should().NotBeNull();
        okResult!.StatusCode.Should().Be(200);
        okResult.Value.Should().BeEquivalentTo(expectedResponse);
    }

    [Fact]
    public async Task GetOverview_WhenUnauthorizedTenant_ReturnsFailureResult()
    {
        _mediator
            .Send(Arg.Any<GetAcademyOverviewQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<AcademyOverviewResponse>(
                    Error.Unauthorized("Missing tenant context")
                )
            );

        var actionResult = await _controller.GetOverview(CancellationToken.None);

        actionResult.Should().NotBeNull();
        (actionResult is not OkObjectResult).Should().BeTrue();
    }
}
