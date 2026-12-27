using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Regression tests verifying <see cref="PublishTenantBrandingCommandHandler"/> clears any stale
/// legacy <c>DraftDashboardThemeJson</c> without overwriting live <c>DashboardThemeJson</c>
/// (which continues to back tenant display preferences under SCRIPE-825).
/// </summary>
public sealed class LegacyStudioPublishPreservationTests
{
    private static readonly Guid UserId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid TenantId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        loc[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.ArgAt<string>(0));
        return loc;
    }

    [Fact]
    public async Task PublishTenantBranding_ClearsStaleDraftDashboardThemeJson_WithoutOverwritingLiveDashboardThemeJson()
    {
        const string liveDisplayPrefs =
            """{"theme":"dark","language":"ar","sidebarCollapsed":true}""";
        var tenant = new Tenant
        {
            Id = TenantId,
            Code = "AHLY",
            Name = "Al-Ahly SC",
            Settings = new TenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                SettingsVersion = 2,
                DraftBrandingJson = """{"primaryColor":"#cc0000"}""",
                DashboardThemeJson = liveDisplayPrefs,
                DraftDashboardThemeJson = """{"theme":"light","stale":true}""",
            },
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(TenantId, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        var customRepo = Substitute.For<ICustomizationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.IsOperationalUser.Returns(true);
        caller.IsImpersonating.Returns(false);
        caller.Id.Returns(UserId);
        caller.TenantId.Returns(TenantId);

        var result = await new PublishTenantBrandingCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            caller,
            CreateLocalizer()
        ).Handle(new PublishTenantBrandingCommand(ExpectedVersion: 2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        tenant.Settings.DraftDashboardThemeJson.Should().BeNull();
        tenant.Settings.DashboardThemeJson.Should().Be(liveDisplayPrefs);
    }

    [Fact]
    public async Task PublishSystemBranding_ClearsStaleDraftDashboardThemeJson_WithoutOverwritingLiveDashboardThemeJson()
    {
        const string liveSystemTheme = """{"theme":"dark"}""";
        var sys = new SystemSettings
        {
            Id = Guid.NewGuid(),
            SettingsVersion = 4,
            DraftBrandingJson = """{"primaryColor":"#112233"}""",
            DashboardThemeJson = liveSystemTheme,
            DraftDashboardThemeJson = """{"theme":"light","stale":true}""",
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        var customRepo = Substitute.For<ICustomizationRepository>();
        customRepo.GetSystemSettingsAsync(Arg.Any<CancellationToken>()).Returns(sys);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.IsOperationalUser.Returns(true);
        caller.IsImpersonating.Returns(false);
        caller.Id.Returns(UserId);
        caller.TenantId.Returns((Guid?)null);
        caller.ContextTenantId.Returns((Guid?)null);
        caller.IsSystemProtectedUser.Returns(true);
        caller.HasPermission("system_settings.update").Returns(true);

        var result = await new PublishTenantBrandingCommandHandler(
            tenantRepo,
            customRepo,
            uow,
            caller,
            CreateLocalizer()
        ).Handle(new PublishTenantBrandingCommand(ExpectedVersion: 4), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        sys.DraftDashboardThemeJson.Should().BeNull();
        sys.DashboardThemeJson.Should().Be(liveSystemTheme);
    }
}
