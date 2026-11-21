using System.Reflection;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;
using Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Admin;
using Identity.Application.Queries.Menu;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

/// <summary>
/// Unit tests verifying Task 6 routing/diagnostic contracts on
/// <see cref="MenusController"/> and <see cref="AdminsController"/>.
/// </summary>
public sealed class AdminEffectiveLandingAndNavigationControllerTests
{
    [Fact]
    public async Task MenusController_GetAuthorizedNavigation_ForwardsRedirect_AndReturnsBootstrapEnvelope()
    {
        var sender = Substitute.For<ISender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        GetAuthorizedNavigationQuery? capturedQuery = null;

        var expected = new AuthorizedNavigationResponse(
            MenuItems: [],
            Routes: ["/venue/bookings"],
            WorkspaceGroups: [],
            AuthorizedRoutes: ["/venue/bookings"],
            WorkspaceRouteMap: new Dictionary<string, IReadOnlyList<string>>
            {
                ["venue"] = ["/venue/bookings"],
            },
            RouteDescriptors: [],
            Landing: new LandingResolutionDto(
                "deep_link",
                "/venue/bookings",
                "venue",
                "ExplicitDeepLink",
                false,
                null
            )
        );

        sender
            .Send(Arg.Any<GetAuthorizedNavigationQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                capturedQuery = ci.Arg<GetAuthorizedNavigationQuery>();
                return Result<AuthorizedNavigationResponse>.Success(expected);
            });

        var controller = new MenusController(sender, idEncryption)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var actionResult = await controller.GetAuthorizedNavigation(
            workspace: null,
            redirect: "/venue/bookings"
        );

        capturedQuery.Should().NotBeNull();
        capturedQuery!.WorkspaceKey.Should().BeNull();
        capturedQuery.Redirect.Should().Be("/venue/bookings");

        var ok = actionResult as OkObjectResult;
        ok.Should().NotBeNull();
        ok!.StatusCode.Should().Be(StatusCodes.Status200OK);
        ok.Value.Should().NotBeNull();
    }

    [Fact]
    public async Task AdminsController_GetEffectiveLanding_EnforcesAdminsView_ForwardsTenantContextId_AndMapsNotFound()
    {
        var method = typeof(AdminsController).GetMethod(
            nameof(AdminsController.GetEffectiveLanding)
        )!;
        method.Should().NotBeNull();
        method
            .GetCustomAttribute<HttpGetAttribute>()!
            .Template.Should()
            .Be("{id}/effective-landing");
        method
            .GetCustomAttributes<PermissionRequiredAttribute>()
            .Select(a => a.Permission)
            .Should()
            .Contain("admins.view");

        var sender = Substitute.For<ISender>();
        var streamSender = Substitute.For<IStreamSender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        GetAdminEffectiveLandingQuery? captured = null;

        var diagnostic = new EffectiveLandingDiagnosticResponse(
            AdminId: "enc-admin",
            EffectiveTenantId: "enc-tenant",
            ActiveContextKey: "00000000-0000-0000-0000-000000000001",
            IsPlatformSuperAdmin: false,
            IsTenantSuperAdmin: false,
            IsMembershipContext: false,
            ActivePreferenceTarget: "workspace:crm",
            Landing: new LandingResolutionDto(
                "menu",
                "/crm/leads",
                "crm",
                "RoleEnforced",
                true,
                "Sales Rep"
            ),
            RoleCandidates:
            [
                new LandingResolutionCandidateTraceDto(
                    "SALES_REP",
                    "Sales Rep",
                    10,
                    true,
                    false,
                    "menu:crm-leads",
                    true,
                    "Selected",
                    "HighestPrecedence"
                ),
            ]
        );

        sender
            .Send(Arg.Any<GetAdminEffectiveLandingQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                captured = ci.Arg<GetAdminEffectiveLandingQuery>();
                return captured.TenantContextId == "enc-out-of-scope"
                    ? Result.Failure<EffectiveLandingDiagnosticResponse>(
                        Error.NotFound("Admin.NotFound", "Admin not found.")
                    )
                    : Result<EffectiveLandingDiagnosticResponse>.Success(diagnostic);
            });

        var controller = new AdminsController(sender, streamSender, idEncryption, currentUser)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var okResult = await controller.GetEffectiveLanding("enc-admin", "enc-tenant");
        captured.Should().NotBeNull();
        captured!.AdminId.Should().Be("enc-admin");
        captured.TenantContextId.Should().Be("enc-tenant");
        var ok = okResult as OkObjectResult;
        ok.Should().NotBeNull();
        ok!.StatusCode.Should().Be(StatusCodes.Status200OK);

        var notFoundResult = await controller.GetEffectiveLanding(
            "enc-admin",
            "enc-out-of-scope"
        );
        var errorObj = notFoundResult as ObjectResult;
        errorObj.Should().NotBeNull();
        errorObj!.StatusCode.Should().Be(StatusCodes.Status404NotFound);
    }

    [Fact]
    public void EntitlementsNavigationAffectingCommands_InvalidateAuthorizedNavigationPrefix()
    {
        IInvalidatesCache publishCmd = new PublishEditionVersionCommand(
            "ed-1",
            "ver-1",
            "Immediate",
            null,
            null
        );
        IInvalidatesCache applyCmd = new DirectApplyEditionFeaturesCommand(
            "ed-1",
            new Dictionary<string, string>()
        );

        publishCmd.CachePrefixesToInvalidate.Should().Contain("AuthorizedNavigation:");
        applyCmd.CachePrefixesToInvalidate.Should().Contain("AuthorizedNavigation:");
    }
}
