using System.Reflection;
using System.Text.Json;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using global::Identity.Infrastructure.Persistence.Seeding;
using Hrms.Infrastructure.Providers;
using Marketplace.Application.Commands.UpdateMarketplaceCommissionRate;
using Media.Application.Queries;
using Media.Infrastructure.Providers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WorkManagement.Infrastructure.Providers;

namespace API.UnitTests.Controllers;

/// <summary>
/// Regression tests verifying SCRIPE-832 capability availability parity, retired customization
/// HTTP 410 Gone contracts, preserved Media backend APIs, and Marketplace/WorkManagement/HRMS
/// feature-gate alignment (UX-DEC-09 / 832-NEG-02..05).
/// </summary>
public sealed class CapabilityAvailabilityAndRetirementControllerTests
{
    private static void AssertGone(IActionResult result, string expectedErrorCode, ISender mediator)
    {
        var obj = result as ObjectResult;
        obj.Should().NotBeNull();
        obj!.StatusCode.Should().Be(StatusCodes.Status410Gone);

        var json = JsonSerializer.SerializeToElement(obj.Value);
        json.GetProperty("statusCode").GetInt32().Should().Be(StatusCodes.Status410Gone);
        json.GetProperty("errorCode").GetString().Should().Be(expectedErrorCode);
        mediator.ReceivedCalls().Should().BeEmpty();
    }

    private static ThemesController CreateThemesController(out ISender mediator)
    {
        mediator = Substitute.For<ISender>();
        return new ThemesController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }

    private static CustomizationController CreateCustomizationController(out ISender mediator)
    {
        mediator = Substitute.For<ISender>();
        return new CustomizationController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IDownloadService>(),
            NullLogger<CustomizationController>.Instance
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }

    [Fact]
    public async Task ThemesController_AllActions_ShouldReturn410Gone_WithoutDispatchOrBodyBinding()
    {
        var controller = CreateThemesController(out var mediator);

        AssertGone(await controller.GetThemes(), "Theme.MarketplaceRetired", mediator);
        AssertGone(await controller.GetFeaturedThemes(), "Theme.MarketplaceRetired", mediator);
        AssertGone(
            await controller.GetThemeBySlug("dark-pro"),
            "Theme.MarketplaceRetired",
            mediator
        );
        AssertGone(await controller.GetFavoriteThemes(), "Theme.MarketplaceRetired", mediator);
        AssertGone(await controller.ApplyTheme("dark-pro"), "Theme.MarketplaceRetired", mediator);
        AssertGone(
            await controller.ToggleFavorite("dark-pro"),
            "Theme.MarketplaceRetired",
            mediator
        );
        AssertGone(await controller.CreateTheme(), "Theme.MarketplaceRetired", mediator);
        AssertGone(await controller.UpdateTheme("dark-pro"), "Theme.MarketplaceRetired", mediator);
        AssertGone(await controller.DeleteTheme("dark-pro"), "Theme.MarketplaceRetired", mediator);
        AssertGone(
            await controller.DeprecateTheme("dark-pro"),
            "Theme.MarketplaceRetired",
            mediator
        );
        AssertGone(
            await controller.DuplicateTheme("dark-pro"),
            "Theme.MarketplaceRetired",
            mediator
        );
        AssertGone(await controller.ReorderThemes(), "Theme.MarketplaceRetired", mediator);

        typeof(ThemesController).GetCustomAttribute<AdminOnlyAttribute>().Should().NotBeNull();
        typeof(ThemesController)
            .GetMethod(nameof(ThemesController.ApplyTheme))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("tenant_settings.update");
        typeof(ThemesController)
            .GetMethod(nameof(ThemesController.CreateTheme))!
            .GetParameters()
            .Should()
            .BeEmpty();
        typeof(ThemesController)
            .GetMethod(nameof(ThemesController.UpdateTheme))!
            .GetParameters()
            .Select(p => p.Name)
            .Should()
            .Equal("slug");
        typeof(ThemesController)
            .GetMethod(nameof(ThemesController.DeprecateTheme))!
            .GetParameters()
            .Select(p => p.Name)
            .Should()
            .Equal("slug");
        typeof(ThemesController)
            .GetMethod(nameof(ThemesController.DuplicateTheme))!
            .GetParameters()
            .Select(p => p.Name)
            .Should()
            .Equal("slug");
        typeof(ThemesController)
            .GetMethod(nameof(ThemesController.ReorderThemes))!
            .GetParameters()
            .Should()
            .BeEmpty();
    }

    [Fact]
    public async Task DashboardPresetsEndpoints_ShouldReturn410Gone_WithoutDispatchOrBodyBinding()
    {
        var controller = CreateCustomizationController(out var mediator);

        AssertGone(
            await controller.GetDashboardPresets(),
            "Customization.DashboardPresetsRetired",
            mediator
        );
        AssertGone(
            await controller.SaveDashboardPreset(),
            "Customization.DashboardPresetsRetired",
            mediator
        );
        AssertGone(
            await controller.ApplyDashboardPreset(),
            "Customization.DashboardPresetsRetired",
            mediator
        );
        AssertGone(
            await controller.DeleteDashboardPreset("enc-preset-id"),
            "Customization.DashboardPresetsRetired",
            mediator
        );

        typeof(CustomizationController)
            .GetMethod(nameof(CustomizationController.SaveDashboardPreset))!
            .GetParameters()
            .Should()
            .BeEmpty();
        typeof(CustomizationController)
            .GetMethod(nameof(CustomizationController.ApplyDashboardPreset))!
            .GetParameters()
            .Should()
            .BeEmpty();
    }

    [Fact]
    public async Task MediasController_AndFeatureProvider_ShouldRemainActive_AndEnforceMediaEnabled()
    {
        var tenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSuperAdmin.Returns(false);
        currentUser.IsSystemProtectedAdmin.Returns(false);

        var localizer = Substitute.For<ILocalizer>();
        localizer["feature.notAvailable"].Returns("Feature unavailable");

        var behavior = new FeatureCheckBehavior<
            GetMediasQuery,
            Result<PagedResult<Media.Application.DTOs.MediasListResponse>>
        >(featureChecker, currentUser, localizer);

        var expectedPage = new PagedResult<Media.Application.DTOs.MediasListResponse>([], 0, 1, 20);

        featureChecker
            .IsEnabledAsync(tenantId, "Media.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        var enabledResult = await behavior.Handle(
            new GetMediasQuery(1, 20, null),
            () => Task.FromResult(Result.Success(expectedPage)),
            CancellationToken.None
        );
        enabledResult.IsSuccess.Should().BeTrue();

        featureChecker
            .IsEnabledAsync(tenantId, "Media.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        var disabledResult = await behavior.Handle(
            new GetMediasQuery(1, 20, null),
            () => Task.FromResult(Result.Success(expectedPage)),
            CancellationToken.None
        );
        disabledResult.IsFailure.Should().BeTrue();
        disabledResult.Error.Type.Should().Be(ErrorType.Forbidden);

        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetMediasQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(expectedPage));
        var mediasController = new MediasController(mediator, currentUser)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        (await mediasController.GetMedias()).Should().BeOfType<OkObjectResult>();

        new MediaFeatureProvider().GetFeatures().Should().Contain(f => f.Key == "Media.Enabled");
    }

    [Fact]
    public async Task UpdateMarketplaceCommissionRateCommand_ShouldEnforceMarketplaceEnabled_WithSuperAdminBypass()
    {
        var command = new UpdateMarketplaceCommissionRateCommand(0.12m);
        ((IRequireFeature)command).RequiredFeatureName.Should().Be("Marketplace.Enabled");
        FeatureGatePolicyRegistry
            .IsExcluded(typeof(UpdateMarketplaceCommissionRateCommand))
            .Should()
            .BeFalse();

        var tenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        var currentUser = Substitute.For<ICurrentUser>();
        var localizer = Substitute.For<ILocalizer>();
        localizer["feature.notAvailable"].Returns("Feature unavailable");

        var behavior = new FeatureCheckBehavior<UpdateMarketplaceCommissionRateCommand, Result>(
            featureChecker,
            currentUser,
            localizer
        );

        // Tenant with Marketplace.Enabled = false -> Forbidden
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSuperAdmin.Returns(false);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        featureChecker
            .IsEnabledAsync(tenantId, "Marketplace.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var disabledRes = await behavior.Handle(
            command,
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );
        disabledRes.IsFailure.Should().BeTrue();
        disabledRes.Error.Type.Should().Be(ErrorType.Forbidden);

        // Non-SuperAdmin platform caller without tenant context -> Forbidden
        currentUser.TenantId.Returns((Guid?)null);
        var missingTenantRes = await behavior.Handle(
            command,
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );
        missingTenantRes.IsFailure.Should().BeTrue();
        missingTenantRes.Error.Type.Should().Be(ErrorType.Forbidden);

        // Tenantless SuperAdmin -> bypasses tenant feature gate
        currentUser.IsSuperAdmin.Returns(true);
        var superAdminRes = await behavior.Handle(
            command,
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );
        superAdminRes.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void MenuProviders_ShouldAlignWorkManagementAndHrmsFlags_AndOmitDeferredMediaPlaceholder()
    {
        var wm = new WorkManagementMenuProvider();
        wm.Workspace.FeatureFlag.Should().Be("WorkManagement.Access");
        var wmGroup = wm.GetMenuItems().Single(i => i.Slug == "work-management-group");
        wmGroup.FeatureFlag.Should().Be("WorkManagement.Access");
        wmGroup
            .Children!.Single(i => i.Slug == "work-items")
            .FeatureFlag.Should()
            .Be("WorkManagement.Enabled");

        var hrms = new HrmsMenuProvider();
        hrms.Workspace.FeatureFlag.Should().Be("Hrms.Access");
        hrms.GetMenuItems()
            .Single(i => i.Slug == "hrms-group")
            .FeatureFlag.Should()
            .Be("Hrms.Enabled");

        var identitySlugs = Flatten(new IdentityMenuProvider().GetMenuItems())
            .Select(i => i.Slug)
            .ToList();
        identitySlugs.Should().NotContain("media-group");
        identitySlugs.Should().NotContain("media");
    }

    private static IEnumerable<Core.Application.Abstractions.Seeding.MenuItemDefinition> Flatten(
        IEnumerable<Core.Application.Abstractions.Seeding.MenuItemDefinition> items
    )
    {
        foreach (var item in items)
        {
            yield return item;
            if (item.Children is not null)
            {
                foreach (var child in Flatten(item.Children))
                {
                    yield return child;
                }
            }
        }
    }
}
