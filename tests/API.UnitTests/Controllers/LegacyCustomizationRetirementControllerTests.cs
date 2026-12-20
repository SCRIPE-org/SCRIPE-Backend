using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Regression tests verifying retired Studio/Dashboard JSON fields are dropped as null no-ops
/// on tenant settings endpoints while governed branding fields and <c>DashboardThemeJson</c>
/// (still backing tenant display prefs) remain active, and <c>customizer-studio</c> is absent
/// from <see cref="IdentityMenuProvider"/> (SCRIPE-825).
/// </summary>
public sealed class LegacyCustomizationRetirementControllerTests
{
    [Fact]
    public async Task UpdateCurrentTenantSettings_DropsRetiredStudioJsonFields_AndPreservesGovernedBrandingAndDashboardTheme()
    {
        UpdateCurrentTenantSettingsCommand? captured = null;
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(
                Arg.Do<UpdateCurrentTenantSettingsCommand>(c => captured = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var controller = new CustomizationController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IDownloadService>(),
            NullLogger<CustomizationController>.Instance
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var result = await controller.UpdateCurrentTenantSettings(
            new UpdateTenantSettingsRequest
            {
                CompanyName = "Al-Ahly SC",
                LogoUrl = "/media/logo.png",
                FaviconUrl = "/media/favicon.png",
                PrimaryColor = "#112233",
                SecondaryColor = "#445566",
                LoginHeadline = "Welcome",
                LoginSubtitle = "Sign in",
                TermsOfServiceUrl = "/terms",
                PrivacyPolicyUrl = "/privacy",
                LoginTextOverridesJson = """{"signIn":"Enter"}""",
                CustomFeaturesJson = """{"badge":"Pro"}""",
                AuthPagesBrandingJson = """{"hero":"minimal"}""",
                DashboardThemeJson = """{"theme":"dark"}""",
                AllowedLayoutsJson = """["studio-grid"]""",
                SlotConfigJson = """{"hero":{"enabled":true}}""",
                DraftDashboardThemeJson = """{"theme":"legacy-draft"}""",
            }
        );

        result.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.AllowedLayoutsJson.Should().BeNull();
        captured.SlotConfigJson.Should().BeNull();
        captured.DraftDashboardThemeJson.Should().BeNull();

        captured.DashboardThemeJson.Should().Be("""{"theme":"dark"}""");
        captured.CompanyName.Should().Be("Al-Ahly SC");
        captured.LogoUrl.Should().Be("/media/logo.png");
        captured.FaviconUrl.Should().Be("/media/favicon.png");
        captured.PrimaryColor.Should().Be("#112233");
        captured.SecondaryColor.Should().Be("#445566");
        captured.LoginHeadline.Should().Be("Welcome");
        captured.LoginSubtitle.Should().Be("Sign in");
        captured.TermsOfServiceUrl.Should().Be("/terms");
        captured.PrivacyPolicyUrl.Should().Be("/privacy");
        captured.LoginTextOverridesJson.Should().Be("""{"signIn":"Enter"}""");
        captured.CustomFeaturesJson.Should().Be("""{"badge":"Pro"}""");
        captured.AuthPagesBrandingJson.Should().Be("""{"hero":"minimal"}""");
    }

    [Fact]
    public async Task UpdateTenantSettings_DropsRetiredStudioJsonFields_AndPreservesGovernedBrandingAndDashboardTheme()
    {
        UpdateTenantSettingsCommand? captured = null;
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(
                Arg.Do<UpdateTenantSettingsCommand>(c => captured = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var controller = new TenantsController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICurrentUser>(),
            NullLogger<TenantsController>.Instance
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var result = await controller.UpdateTenantSettings(
            "enc-tenant-id",
            new UpdateTenantSettingsRequest
            {
                CompanyName = "Al-Ahly SC",
                PrimaryColor = "#112233",
                TermsOfServiceUrl = "/terms",
                PrivacyPolicyUrl = "/privacy",
                LoginTextOverridesJson = """{"signIn":"Enter"}""",
                CustomFeaturesJson = """{"badge":"Pro"}""",
                DashboardThemeJson = """{"theme":"dark"}""",
                AllowedLayoutsJson = """["studio-grid"]""",
                SlotConfigJson = """{"hero":{"enabled":true}}""",
                DraftDashboardThemeJson = """{"theme":"legacy-draft"}""",
            }
        );

        result.Should().BeOfType<NoContentResult>();
        captured.Should().NotBeNull();
        captured!.AllowedLayoutsJson.Should().BeNull();
        captured.SlotConfigJson.Should().BeNull();
        captured.DraftDashboardThemeJson.Should().BeNull();

        captured.DashboardThemeJson.Should().Be("""{"theme":"dark"}""");
        captured.CompanyName.Should().Be("Al-Ahly SC");
        captured.PrimaryColor.Should().Be("#112233");
        captured.TermsOfServiceUrl.Should().Be("/terms");
        captured.PrivacyPolicyUrl.Should().Be("/privacy");
        captured.LoginTextOverridesJson.Should().Be("""{"signIn":"Enter"}""");
        captured.CustomFeaturesJson.Should().Be("""{"badge":"Pro"}""");
    }

    [Fact]
    public void IdentityMenuProvider_ShouldOmitRetiredCustomizerStudioMenuItem()
    {
        var items = new IdentityMenuProvider()
            .GetMenuItems()
            .SelectMany(g => new[] { g }.Concat(g.Children ?? []))
            .ToList();

        items.Should().NotContain(i => i.Slug == "customizer-studio");
        items.Should().NotContain(i => i.Route == "/customizer");
    }
}
