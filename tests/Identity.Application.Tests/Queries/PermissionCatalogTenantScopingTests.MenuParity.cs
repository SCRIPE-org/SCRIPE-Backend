using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Seeding;
using NSubstitute;
using WorkspaceContextScope = Identity.Domain.Entities.WorkspaceContextScope;
using WorkspaceType = Identity.Domain.Entities.WorkspaceType;

namespace Identity.Application.Tests.Queries;

public sealed partial class PermissionCatalogTenantScopingTests
{
    [Fact]
    public async Task IdentityMenuProvider_ExposesAuditSecurityAndAlignedPayoutsForAuthorizedTenantAdmins()
    {
        var items = new IdentityMenuProvider()
            .GetMenuItems()
            .SelectMany(g => new[] { g }.Concat(g.Children ?? []))
            .ToList();

        var audit = items.Single(i => i.Slug == "audit");
        var security = items.Single(i => i.Slug == "security");
        var payouts = items.Single(i => i.Slug == "payouts");
        var analytics = items.Single(i => i.Slug == "analytics");
        var recycleBin = items.Single(i => i.Slug == "recycle-bin");
        var idProviders = items.Single(i => i.Slug == "identity-providers");
        var oauthApps = items.Single(i => i.Slug == "oauth-apps");
        var customizer = items.Single(i => i.Slug == "customizer-studio");

        audit.Route.Should().Be("/audit");
        audit.Resource.Should().Be("audit");
        audit.FeatureFlag.Should().Be("Identity.Audit.Enabled");
        audit.RequiresPlatformContext.Should().BeFalse();

        security.Route.Should().Be("/security");
        security.Resource.Should().Be("security");
        security.FeatureFlag.Should().Be("Identity.SecurityPage.Enabled");
        security.RequiresPlatformContext.Should().BeFalse();

        payouts.Route.Should().Be("/entitlements/payouts");
        payouts.Resource.Should().Be("tenant_stripe_connect.view");
        payouts.FeatureFlag.Should().Be("Entitlements.TenantStripeConnect.Enabled");
        payouts.RequiresTenantContext.Should().BeTrue();

        analytics.FeatureFlag.Should().Be("Identity.Dashboard.Enabled");
        recycleBin.FeatureFlag.Should().Be("Identity.RecycleBin.Enabled");
        idProviders.FeatureFlag.Should().Be("Identity.IdentityProviders.Enabled");
        oauthApps.FeatureFlag.Should().Be("Identity.OAuthApps.Enabled");
        customizer.FeatureFlag.Should().Be("Tenancy.Settings.Enabled");

        items
            .Single(i => i.Slug == "my-stripe-account")
            .FeatureFlag.Should()
            .Be("Entitlements.TenantStripeConnect.Enabled");
        items
            .Single(i => i.Slug == "my-payment-methods")
            .FeatureFlag.Should()
            .Be("Entitlements.TenantGateways.Enabled");
        items
            .Single(i => i.Slug == "tenant-plans")
            .FeatureFlag.Should()
            .Be("Entitlements.TenantPlans.Enabled");
        items
            .Single(i => i.Slug == "user-subscriptions")
            .FeatureFlag.Should()
            .Be("Entitlements.UserSubscriptions.Enabled");
        items
            .Single(i => i.Slug == "tenant-feature-definitions")
            .FeatureFlag.Should()
            .Be("Entitlements.TenantPlans.Enabled");
        items
            .Single(i => i.Slug == "tenant-settings")
            .FeatureFlag.Should()
            .Be("Tenancy.Settings.Enabled");

        // Evaluate through MenuAccessEvaluator as a tenant admin holding aligned permissions and live enabled features
        var tenantId = Guid.NewGuid();
        var adminWs = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Administration",
            NameAr = "الإدارة",
            Type = WorkspaceType.Admin,
            ContextScope = WorkspaceContextScope.Both,
            IsEnabled = true,
        };
        var activeItems = new[]
        {
            audit,
            security,
            payouts,
            analytics,
            recycleBin,
            idProviders,
            oauthApps,
            customizer,
        }
            .Select(def => new MenuItem
            {
                Id = Guid.NewGuid(),
                WorkspaceId = adminWs.Id,
                Slug = def.Slug,
                NameEn = def.NameEn,
                NameAr = def.NameAr,
                Href = def.Route,
                Resource = def.Resource,
                FeatureFlag = def.FeatureFlag,
                RequiresTenantContext = def.RequiresTenantContext,
                RequiresPlatformContext = def.RequiresPlatformContext,
                IsActive = true,
                Order = def.SortOrder,
            })
            .ToList();

        var enabledFeatureChecker = Substitute.For<IFeatureChecker>();
        enabledFeatureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var eval = await new MenuAccessEvaluator().EvaluateAsync(
            new MenuAccessEvaluationContext(
                AdminId: Guid.NewGuid(),
                EffectiveTenantId: tenantId,
                ClaimTenantId: tenantId,
                IsSuperAdmin: false,
                IsSystemProtectedAdmin: false,
                EnabledWorkspaces: [adminWs],
                ActiveMenuItems: activeItems,
                AdminPermissions: new HashSet<string>(
                    [
                        "audit.view",
                        "security.view",
                        "tenant_stripe_connect.view",
                        "analytics.view",
                        "recycle_bin.view",
                        "identity_providers.view",
                        "oauth_apps.view",
                        "tenant_settings.view",
                    ],
                    StringComparer.OrdinalIgnoreCase
                ),
                PlatformOnlyPermissions: new HashSet<string>(
                    ["billing.manage", "tenants.view"],
                    StringComparer.OrdinalIgnoreCase
                ),
                ExplicitlyHiddenByRole: new HashSet<Guid>(),
                OverridesByMenuItemId: new Dictionary<Guid, TenantMenuOverride>(),
                FeatureChecker: enabledFeatureChecker
            ),
            CancellationToken.None
        );

        eval.AuthorizedRoutes.Should()
            .BeEquivalentTo([
                "/analytics",
                "/audit",
                "/customizer",
                "/entitlements/payouts",
                "/recycle-bin",
                "/security",
                "/settings/identity-providers",
                "/settings/oauth-apps",
            ]);

        // Commercial tenant IsSuperAdmin with disabled edition flags must see FeatureDisabled (never Authorized)
        var disabledFeatureChecker = Substitute.For<IFeatureChecker>();
        disabledFeatureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var disabledEval = await new MenuAccessEvaluator().EvaluateAsync(
            new MenuAccessEvaluationContext(
                AdminId: Guid.NewGuid(),
                EffectiveTenantId: tenantId,
                ClaimTenantId: tenantId,
                IsSuperAdmin: true,
                IsSystemProtectedAdmin: false,
                EnabledWorkspaces: [adminWs],
                ActiveMenuItems: activeItems,
                AdminPermissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                PlatformOnlyPermissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                ExplicitlyHiddenByRole: new HashSet<Guid>(),
                OverridesByMenuItemId: new Dictionary<Guid, TenantMenuOverride>(),
                FeatureChecker: disabledFeatureChecker
            ),
            CancellationToken.None
        );

        disabledEval.AuthorizedRoutes.Should().BeEmpty();
        disabledEval
            .RouteDescriptors.Should()
            .OnlyContain(d => d.AccessState == MenuAccessState.FeatureDisabled);
    }
}
