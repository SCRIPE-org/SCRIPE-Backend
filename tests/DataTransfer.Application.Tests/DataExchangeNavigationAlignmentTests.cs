using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using DataTransfer.Infrastructure.Providers;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using NSubstitute;
using WorkspaceContextScope = Identity.Domain.Entities.WorkspaceContextScope;
using WorkspaceType = Identity.Domain.Entities.WorkspaceType;

namespace DataTransfer.Application.Tests;

public sealed class DataExchangeNavigationAlignmentTests
{
    [Fact]
    public void DataTransferMenuProvider_ContainsNoOptionCGuidanceFlags_AndRequiresTenantContext()
    {
        typeof(MenuItemDefinition).GetProperty("SupportsTenantGuidance").Should().BeNull();
        typeof(MenuItem).GetProperty("SupportsTenantGuidance").Should().BeNull();

        var provider = new DataTransferMenuProvider();
        var items = provider.GetMenuItems();

        items.Should().ContainSingle(i => i.Slug == "data-transfer-group");
        var group = items[0];
        group.RequiresTenantContext.Should().BeTrue();
        group.FeatureFlag.Should().Be("DataTransfer.Access");
        group.Children.Should().HaveCount(3);
        group
            .Children.Select(c => c.Route)
            .Should()
            .BeEquivalentTo("/data-exchange", "/data-exchange/jobs", "/data-exchange/presets");
        group
            .Children.Should()
            .AllSatisfy(c =>
            {
                c.RequiresTenantContext.Should().BeTrue();
                c.FeatureFlag.Should().Be("DataTransfer.Access");
            });
    }

    [Fact]
    public async Task DataTransferRoutes_TransitionFromTenantContextRequired_ToFeatureDisabled_ToAuthorized()
    {
        var adminWs = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Administration",
            NameAr = "الإدارة",
            Type = WorkspaceType.Admin,
            ContextScope = WorkspaceContextScope.Both,
            IsEnabled = true,
            SortOrder = 1,
        };

        var group = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = adminWs.Id,
            Slug = "data-transfer-group",
            NameEn = "Data Exchange",
            NameAr = "تبادل البيانات",
            Resource = "datatransfer.jobs.view",
            FeatureFlag = "DataTransfer.Access",
            RequiresTenantContext = true,
            IsActive = true,
            Order = 85,
        };
        var entitiesItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = adminWs.Id,
            ParentMenuItemId = group.Id,
            Slug = "data-transfer-entities",
            NameEn = "Entity Catalog",
            NameAr = "كتالوج الكيانات",
            Href = "/data-exchange",
            Resource = "datatransfer.jobs.view",
            FeatureFlag = "DataTransfer.Access",
            RequiresTenantContext = true,
            IsActive = true,
            Order = 1,
        };

        var evaluator = new MenuAccessEvaluator();
        var tenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();

        var contextWithoutTenant = new MenuAccessEvaluationContext(
            AdminId: Guid.NewGuid(),
            EffectiveTenantId: null,
            ClaimTenantId: null,
            IsSuperAdmin: true,
            IsSystemProtectedAdmin: false,
            EnabledWorkspaces: [adminWs],
            ActiveMenuItems: [group, entitiesItem],
            AdminPermissions: new HashSet<string>(
                ["datatransfer.jobs.view"],
                StringComparer.OrdinalIgnoreCase
            ),
            PlatformOnlyPermissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            ExplicitlyHiddenByRole: new HashSet<Guid>(),
            OverridesByMenuItemId: new Dictionary<Guid, TenantMenuOverride>(),
            FeatureChecker: featureChecker
        );

        var r1 = await evaluator.EvaluateAsync(contextWithoutTenant, CancellationToken.None);
        r1.RouteDescriptors.Should()
            .ContainSingle(d =>
                d.Route == "/data-exchange"
                && d.AccessState == MenuAccessState.TenantContextRequired
                && d.RequiresTenantContext
            );

        // Non-protected SuperAdmin drilled into tenant where DataTransfer.Access is disabled
        featureChecker
            .IsEnabledAsync(tenantId, "DataTransfer.Access", Arg.Any<CancellationToken>())
            .Returns(false);
        var r2 = await evaluator.EvaluateAsync(
            contextWithoutTenant with
            {
                EffectiveTenantId = tenantId,
            },
            CancellationToken.None
        );
        r2.RouteDescriptors.Should()
            .ContainSingle(d =>
                d.Route == "/data-exchange"
                && d.AccessState == MenuAccessState.FeatureDisabled
                && d.RequiredFeature == "DataTransfer.Access"
            );

        // Drilled into tenant where DataTransfer.Access is enabled
        featureChecker
            .IsEnabledAsync(tenantId, "DataTransfer.Access", Arg.Any<CancellationToken>())
            .Returns(true);
        var r3 = await evaluator.EvaluateAsync(
            contextWithoutTenant with
            {
                EffectiveTenantId = tenantId,
            },
            CancellationToken.None
        );
        r3.RouteDescriptors.Should()
            .ContainSingle(d =>
                d.Route == "/data-exchange" && d.AccessState == MenuAccessState.Authorized
            );
    }
}
